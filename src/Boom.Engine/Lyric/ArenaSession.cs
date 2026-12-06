using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public sealed class ArenaSession
{
    private const float PIT_DEPTH = 18f, STEP = 1f / RoadChase.HERTZ;
    private const string SONIC = "Sonic";
    private const int START = 0;
    private readonly ArenaBattlePlan _plan;
    private readonly ImmutableArray<LevelCheckpoint> _checkpoints;
    private readonly ImmutableArray<LevelCrown> _crowns;
    private readonly ImmutableArray<TubeRide> _tubes;
    public ArenaFight Fight { get; }
    public ArenaPlayer Player { get; private set; }
    public Vector3 Checkpoint { get; set; }
    public float CheckpointHeading { get; private set; }
    public int CheckpointNumber { get; private set; } = START;
    public ImmutableHashSet<string> Crowns { get; private set; } = [];
    public TubeRiding? Riding { get; private set; }
    public bool InputEnabled => Fight.Tick >= _plan.InputLockTicks;

    public ArenaSession(ChaseArrival arrival, int rings, ArenaBattlePlan plan, ImmutableArray<LevelCheckpoint> checkpoints = default,
        ImmutableArray<LevelCrown> crowns = default, ImmutableArray<TubeRide> tubes = default)
    {
        if (!arrival.Hero.Equals(SONIC, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Expected Sonic at the opening arena.");

        _plan = plan;
        _checkpoints = checkpoints.IsDefault ? [] : checkpoints;
        _crowns = crowns.IsDefault ? [] : crowns;
        _tubes = tubes.IsDefault ? [] : tubes;
        Fight = new(plan, rings);
        Player = new ArenaPlayer(arrival.Position, arrival.Heading, FallSpeed: ArenaPlayer.REST, Grounded: false, AirJumpUsed: false, Slamming: false,
            Hero: LyricHero.Sonic, TripleJumpUsed: false, Gliding: false, Climbing: null);
        Checkpoint = arrival.Position;
        CheckpointHeading = arrival.Heading;
    }

    public static ArenaSession FromChase(ChaseStory chase, ArenaBattlePlan plan, ImmutableArray<LevelCheckpoint> checkpoints = default,
        ImmutableArray<LevelCrown> crowns = default, ImmutableArray<TubeRide> tubes = default) =>
        new(chase.Arrival ?? throw new InvalidOperationException("The road chase has not reached the arena."), chase.State.RingCount, plan, checkpoints, crowns, tubes);

    public ArenaFightFrame Step(ArenaInput input, IArenaPlayerTerrain terrain)
    {
        if (Fight.Movie != null)
            return new(new([]), false);

        if (Riding is {} riding)
            return _Ride(riding, terrain);

        var cleared = Fight.Music != null;
        if (!InputEnabled && !cleared)
            input = default;

        var moved = Player.Move(input, terrain);
        var fell = !moved.Grounded && moved.Feet.Z < Checkpoint.Z - PIT_DEPTH && !terrain.Height(moved.Feet, float.MinValue, moved.Feet.Z).HasValue;
        var stomp = (Player.Slamming || input.Slam && !Player.Grounded) && moved.Grounded;
        var next = fell ? new ArenaPlayer(Checkpoint, CheckpointHeading, FallSpeed: ArenaPlayer.REST, Grounded: false, AirJumpUsed: false, Slamming: false,
            Hero: moved.Hero, TripleJumpUsed: false, Gliding: false, Climbing: null) : moved;
        if (!fell)
        {
            _Reach(next.Feet);
            _Collect(LevelCrown.Pelvis(next.Feet, next.Hero));
            _Board(next);
        }

        if (cleared)
        {
            Player = next;
            return new(new([]), fell);
        }

        var frame = Fight.Step(next.Feet, input.Attack, stomp, terrain);
        Player = next;
        if (frame.Respawn)
            _Respawn();
        return fell ? frame with { Respawn = true } : frame;
    }

    private ArenaFightFrame _Ride(TubeRiding riding, IArenaPlayerTerrain terrain)
    {
        var tube = _tubes[riding.Tube];
        var step = tube.Speed * STEP;
        var gap = tube.At(riding.Distance) - Player.Feet;
        var approaching = gap.Length() > step;
        var distance = approaching ? riding.Distance : Math.Min(riding.Distance + step, tube.Length);
        var feet = approaching ? Player.Feet + gap * (step / gap.Length()) : tube.At(distance);
        Player = new ArenaPlayer(feet, approaching ? Player.Heading : tube.Heading(distance), FallSpeed: ArenaPlayer.REST, Grounded: false, AirJumpUsed: false, Slamming: false,
            Hero: Player.Hero, TripleJumpUsed: false, Gliding: false, Climbing: null);
        Riding = !approaching && distance >= tube.Length ? null : riding with { Distance = distance };
        _Collect(LevelCrown.Pelvis(feet, Player.Hero));
        var frame = Fight.Step(feet, false, false, terrain);
        if (frame.Respawn)
            _Respawn();
        return frame;
    }

    private void _Respawn()
    {
        Player = new ArenaPlayer(Checkpoint, CheckpointHeading, FallSpeed: ArenaPlayer.REST, Grounded: false, AirJumpUsed: false, Slamming: false,
            Hero: Player.Hero, TripleJumpUsed: false, Gliding: false, Climbing: null);
        Riding = null;
    }

    private void _Board(ArenaPlayer player)
    {
        var tube = Enumerable.Range(START, _tubes.Length).Where(index => _tubes[index].Boards(player.Feet, player.FallSpeed)).ToArray();
        Riding = tube is [var index, ..] ? new(index, _tubes[index].Closest(player.Feet)) : null;
    }

    private void _Collect(Vector3 pelvis) =>
        Crowns = Crowns.Union(_crowns.Where(crown => crown.Touches(pelvis)).Select(crown => crown.Stat));

    private void _Reach(Vector3 feet)
    {
        if (_checkpoints.Where(checkpoint => checkpoint.Number > CheckpointNumber && checkpoint.Reached(feet))
                .OrderByDescending(checkpoint => checkpoint.Number).ToArray() is not [var reached, ..])
            return;

        (Checkpoint, CheckpointHeading, CheckpointNumber) = (reached.Spawn, reached.Heading, reached.Number);
    }
}
