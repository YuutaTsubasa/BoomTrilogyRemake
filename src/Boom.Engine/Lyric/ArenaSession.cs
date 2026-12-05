using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public sealed class ArenaSession
{
    private const float PIT_DEPTH = 18f;
    private const string SONIC = "Sonic";
    private const int START = 0;
    private readonly ArenaBattlePlan _plan;
    private readonly ImmutableArray<LevelCheckpoint> _checkpoints;
    private readonly ImmutableArray<LevelCrown> _crowns;
    public ArenaFight Fight { get; }
    public ArenaPlayer Player { get; private set; }
    public Vector3 Checkpoint { get; set; }
    public float CheckpointHeading { get; private set; }
    public int CheckpointNumber { get; private set; } = START;
    public ImmutableHashSet<string> Crowns { get; private set; } = [];
    public bool InputEnabled => Fight.Tick >= _plan.InputLockTicks;

    public ArenaSession(ChaseArrival arrival, int rings, ArenaBattlePlan plan, ImmutableArray<LevelCheckpoint> checkpoints = default,
        ImmutableArray<LevelCrown> crowns = default)
    {
        if (!arrival.Hero.Equals(SONIC, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Expected Sonic at the opening arena.");

        _plan = plan;
        _checkpoints = checkpoints.IsDefault ? [] : checkpoints;
        _crowns = crowns.IsDefault ? [] : crowns;
        Fight = new(plan, rings);
        Player = new(arrival.Position, arrival.Heading);
        Checkpoint = arrival.Position;
        CheckpointHeading = arrival.Heading;
    }

    public static ArenaSession FromChase(ChaseStory chase, ArenaBattlePlan plan, ImmutableArray<LevelCheckpoint> checkpoints = default,
        ImmutableArray<LevelCrown> crowns = default) =>
        new(chase.Arrival ?? throw new InvalidOperationException("The road chase has not reached the arena."), chase.State.Rings.Count, plan, checkpoints, crowns);

    public ArenaFightFrame Step(ArenaInput input, IArenaPlayerTerrain terrain)
    {
        if (Fight.Movie != null)
            return new(new([]), false);

        var cleared = Fight.Music != null;
        if (!InputEnabled && !cleared)
            input = default;

        var moved = Player.Move(input, terrain);
        var fell = !moved.Grounded && moved.Feet.Z < Checkpoint.Z - PIT_DEPTH && !terrain.Height(moved.Feet, float.MinValue, moved.Feet.Z).HasValue;
        var stomp = (Player.Slamming || input.Slam && !Player.Grounded) && moved.Grounded;
        var next = fell ? new ArenaPlayer(Checkpoint, CheckpointHeading) { Hero = moved.Hero } : moved;
        if (!fell)
        {
            _Reach(next.Feet);
            _Collect(next.Feet + Vector3.UnitZ * LevelCrown.SONIC_BIND_POSE_PELVIS_HEIGHT);
        }
        if (cleared)
        {
            Player = next;
            return new(new([]), fell);
        }

        var frame = Fight.Step(next.Feet, input.Attack, stomp, terrain);
        Player = frame.Respawn ? new(Checkpoint, CheckpointHeading) { Hero = next.Hero } : next;
        return fell ? frame with { Respawn = true } : frame;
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
