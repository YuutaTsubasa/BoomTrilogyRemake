using System.Numerics;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

internal static class OpeningPlayCheck
{
    private readonly record struct Route(string Name, bool Airborne, int Ticks, Vector3 Feet);
    private const string END = "L01-10";
    private const string MUSIC = "Sounds:music_level_01:L01_05_GP_DiscoveredPath";
    private const int START = 0, STEER_TICKS = 12, ROAD_JUMP = 30, CHASE_LIMIT = 7200, SWING_PERIOD = 12, ROUTE_RING_LOSS = 20;
    private const int DOUBLE_JUMP = 8, STOMP = 17, SPAWNS = 7, POSITIVE = 1, ARENA_CHECKPOINT = 20;
    private const float FULL = 1f, REST = 0f, TURN = .8f, POSITION_TOLERANCE = .005f;
    private static readonly Route[] ROUTES = [new("ground", false, 493, new(757.52484f, 733.7386f, 85.84995f)),
        new("air", true, 469, new(756.9754f, 733.8278f, 85.85092f))];

    public static void Run(OpeningStage stage, TextWriter output)
    {
        var first = Chase(stage);
        output.WriteLine($"Chase reached the arena in {first.Chase.State.Tick} frames with {first.Chase.State.RingCount} rings.");
        Array.ForEach(ROUTES, route => _Fight(route == ROUTES[START] ? first : Chase(stage, first), stage.Battle.InputLockTicks, route, output));
    }

    internal static OpeningRun Chase(OpeningStage stage, OpeningRun? same = null)
    {
        var run = new OpeningRun(stage);
        var arrived = Enumerable.Range(START, CHASE_LIMIT).Any(tick =>
        {
            run.FinishMovie();
            run.Step(new(tick < STEER_TICKS ? FULL : REST, tick == ROAD_JUMP), default);
            return run.Phase == OpeningPhase.Arena;
        });
        var story = run.Chase;
        if (!arrived || story.State.Rings.IsEmpty || same?.Chase.State is {} earlier
            && (earlier.Tick != story.State.Tick || !earlier.Rings.SetEquals(story.State.Rings)))
            throw new InvalidDataException($"Chase ended at frame {story.State.Tick} with {story.State.RingCount} rings and arrival={arrived}.");

        return run;
    }

    private static void _Fight(OpeningRun run, int lockTicks, Route route, TextWriter output)
    {
        var session = run.Arena!;
        var fight = session.Fight;
        var exitRings = Math.Max(START, fight.Rings - ROUTE_RING_LOSS);
        var spawned = new HashSet<ArenaEnemyId>();
        var completed = Enumerable.Range(START, route.Ticks).Any(tick =>
        {
            var input = _Pursue(session, tick);
            if (route.Airborne && tick < lockTicks)
                input = new(FULL, FULL, FULL, Jump: true, Slam: true, Attack: true, HoldJump: false, NextHero: false);
            else if (route.Airborne && tick - lockTicks <= STOMP)
                input = input with { Turn = TURN, Jump = tick - lockTicks is START or DOUBLE_JUMP, Slam = tick - lockTicks == STOMP };
            var result = run.Step(default, input) ?? throw new InvalidDataException($"{route.Name} stopped stepping at {fight.Tick}.");
            spawned.UnionWith(result.Events.Spawned.Select(enemy => enemy.Id));
            return result.Events.Movie != null;
        });
        if (!completed || run.Movie != END || fight.Tick != route.Ticks || !fight.Enemies.IsEmpty || fight.Rings != exitRings
            || spawned.Count != SPAWNS || Vector3.Distance(run.Feet, route.Feet) > POSITION_TOLERANCE || session.CheckpointNumber != ARENA_CHECKPOINT)
            throw new InvalidDataException($"{route.Name} ended at {fight.Tick}, feet {run.Feet}, rings {fight.Rings}, spawned {spawned.Count}, remaining {fight.Enemies.Count}, movie {run.Movie}, checkpoint {session.CheckpointNumber}.");

        run.FinishMovie();
        var cleared = run.Feet;
        var roam = run.Step(default, new ArenaInput(FULL, REST, REST, Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false));
        if (run.Phase != OpeningPhase.Cleared || run.Music != MUSIC || roam is not { Respawn: false, Events.Spawned.IsEmpty: true }
            || fight.Tick != route.Ticks || run.Feet == cleared)
            throw new InvalidDataException($"Unexpected {route.Name} ending: {run.Phase}, music {run.Music}, feet {cleared} -> {run.Feet}.");

        output.WriteLine($"{route.Name} cleared {spawned.Count} enemies in {fight.Tick} frames with {fight.Rings} rings at checkpoint {session.CheckpointNumber}, {END}, {run.Music}.");
    }

    private static ArenaInput _Pursue(ArenaSession session, int tick)
    {
        var player = session.Player;
        var closest = session.Fight.Visible.OrderBy(enemy => Vector3.DistanceSquared(enemy.Position, player.Feet)).Select(enemy => (Vector3?)enemy.Position).FirstOrDefault();
        var delta = closest is {} position ? position - player.Feet : Vector3.Zero;
        var direction = new Vector2(delta.X, delta.Y);
        direction = direction.LengthSquared() > POSITIVE ? Vector2.Normalize(direction) : Vector2.Zero;
        var forward = new Vector2(MathF.Sin(player.Heading), MathF.Cos(player.Heading));
        return new ArenaInput(Vector2.Dot(direction, forward), Vector2.Dot(direction, new(forward.Y, -forward.X)), REST,
            Jump: false, Slam: false, Attack: tick % SWING_PERIOD == START, HoldJump: false, NextHero: false);
    }
}
