using System.Collections.Immutable;
using System.Numerics;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Player.Lyric;

public readonly record struct LyricEnemy(Vector3 Position, float Heading, string Clip);

public sealed class LyricSession
{
    public const string CHASE_CLIP = "run_fast", ARENA_RUN_CLIP = "run_16", ARENA_IDLE_CLIP = "combat_idle";
    public const string ENEMY_RUN_CLIP = "nav_run_forward", ENEMY_IDLE_CLIP = "nav_idle";
    public const string AIR_CLIP = "jump_idle", DOUBLE_JUMP_CLIP = "doublejump_start", TRIPLE_JUMP_CLIP = "triplejump_start";
    private const float STILL = 1e-6f;
    private const int FIRST = 0;
    private readonly OpeningStage _stage;
    private readonly ChaseCompanion _companion = ChaseCompanion.Following();
    private int _clipStart;
    public OpeningRun Run { get; }
    public Vector3 Forward { get; private set; } = Vector3.UnitY;
    public int Ticks { get; private set; }
    public bool Moving { get; private set; }
    public ImmutableArray<LyricEnemy> Swordsmen { get; private set; } = [];
    public string Clip { get; private set; } = CHASE_CLIP;
    public float ClipSeconds => (Ticks - _clipStart) / (float)RoadChase.HERTZ;
    public LyricHero Hero => Run.Arena?.Player.Hero ?? LyricHero.Sonic;
    public int RingCount => Run.Arena?.Fight.Rings ?? Run.Chase.State.RingCount;
    public ChaseCompanionPlace? Companion => Run.Phase == OpeningPhase.Chase ? _companion.Place(Forward) : null;
    public float Seconds => Ticks / (float)RoadChase.HERTZ;
    public string? Tip => Run.Phase == OpeningPhase.Chase && Run.Chase.State.Tip is string key
        ? _stage.Tips.Where(tip => tip.Key == key).Select(tip => tip.Text).FirstOrDefault()
        : null;

    public IReadOnlyDictionary<string, Vector3> Moved => (Run.Chase.State.Sequences ?? ImmutableSortedDictionary<string, int>.Empty)
        .Join(_stage.Sequences, started => started.Key, sequence => sequence.Name,
            (started, sequence) => sequence.Pose((Run.Chase.State.Tick - started.Value) / (float)RoadChase.HERTZ))
        .SelectMany(pose => pose).GroupBy(pair => pair.Key, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Last().Value, StringComparer.Ordinal);
    public float Heading => Run.Arena?.Player.Heading ?? MathF.Atan2(Forward.X, Forward.Y);

    public (Vector3 Eye, Vector3 Target, float FieldOfView) Camera => Run.Arena != null
        ? LyricCamera.Arena(Run.Feet, Heading)
        : Run.Chase.State.Camera is {} chase
            ? LyricCamera.Follow(chase.View(Run.Feet))
            : LyricCamera.Chase(Run.Feet, Forward);

    public IEnumerable<Vector3> Rings => Run.Phase == OpeningPhase.Chase
        ? _stage.Rings.Items.Where(ring => !Run.Chase.State.Rings.Contains(ring.Name)).Select(ring => ring.Position)
        : [];

    public LyricSession(OpeningStage stage, ChaseStoryState? saved = null)
    {
        _stage = stage;
        Run = new OpeningRun(stage, saved);
    }

    public void Step(ChaseInput chase, ArenaInput arena)
    {
        Run.FinishMovie();
        var before = Run.Feet;
        var enemies = Run.Arena?.Fight.Enemies ?? ImmutableDictionary<ArenaEnemyId, ArenaSwordsman>.Empty;
        var chasing = Run.Phase == OpeningPhase.Chase;
        Run.Step(chase, arena);
        var moved = Run.Feet - before;
        Moving = moved.LengthSquared() > STILL;
        if (chasing && Run.Phase == OpeningPhase.Chase && Moving)
            Forward = Vector3.Normalize(moved);
        _Follow();
        Swordsmen = (Run.Arena?.Fight.Visible ?? []).OrderBy(enemy => enemy.Spawn.Id.Controller).ThenBy(enemy => enemy.Spawn.Id.Point)
            .ThenBy(enemy => enemy.Spawn.Id.Index).Select(enemy => _Enemy(enemy, enemies)).ToImmutableArray();
        Ticks++;
        var clip = HeroClip(Run.Arena?.Player, Moving);
        if (clip != Clip)
            _clipStart = Ticks;
        Clip = clip;
    }

    public void Advance(int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        Enumerable.Range(FIRST, ticks).Aggregate(this, (session, _) =>
        {
            session.Step(default, default);
            return session;
        });
    }

    private void _Follow()
    {
        if (Run.Phase == OpeningPhase.Chase)
            _companion.Record(Run.Feet);
        else
            _companion.Reset();
    }

    internal static string HeroClip(ArenaPlayer? player, bool moving) => player switch
    {
        null => CHASE_CLIP,
        { Grounded: false, Hero: LyricHero.Amy, TripleJumpUsed: true } => TRIPLE_JUMP_CLIP,
        { Grounded: false, Gliding: true } => AIR_CLIP,
        { Grounded: false, AirJumpUsed: true } => DOUBLE_JUMP_CLIP,
        { Grounded: false } => AIR_CLIP,
        _ when moving => ARENA_RUN_CLIP,
        _ => ARENA_IDLE_CLIP
    };

    private static LyricEnemy _Enemy(ArenaSwordsman enemy, ImmutableDictionary<ArenaEnemyId, ArenaSwordsman> before)
    {
        var running = before.TryGetValue(enemy.Spawn.Id, out var last) && Vector3.DistanceSquared(last.Position, enemy.Position) > STILL;
        return new(enemy.Position, enemy.Heading, running ? ENEMY_RUN_CLIP : ENEMY_IDLE_CLIP);
    }
}
