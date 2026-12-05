using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public sealed class RoadChase : Simulation<ChaseRide, ChaseInput>
{
    public const int HERTZ = 60;
    private const float REST = 0, FULL = 1, STEP = FULL / HERTZ;
    private const float SPEED = 32, STEER = 10, JUMP = 9, GRAVITY = 25;
    private readonly RoadDefinition _road;

    public RoadFrame Frame => _road.Path.At(State.Distance);
    public Vector3 Feet => FeetAt(State);

    public Vector3 FeetAt(ChaseRide state)
    {
        _Validate(_road, state);
        var frame = _road.Path.At(state.Distance);
        return frame.Position + frame.Right * state.Lane + frame.Up * state.Lift;
    }
    public Vector3 ForwardAt(ChaseRide state)
    {
        _Validate(_road, state);
        return _road.Path.At(state.Distance).Forward;
    }

    public bool Finished => State.Distance == _road.Path.Length;

    public RoadChase(RoadDefinition road, ChaseRide? saved = null) : base(_Start(road, saved)) => _road = road;

    public override ChaseRide Advance(ChaseRide state, ChaseInput input)
    {
        _Validate(_road, state);
        if (!float.IsFinite(input.Side))
            throw new ArgumentOutOfRangeException(nameof(input));

        if (state.Distance == _road.Path.Length)
            return state;

        var distance = Math.Min(_road.Path.Length, state.Distance + SPEED * STEP);
        var side = Math.Clamp(input.Side, -FULL, FULL);
        var lane = Math.Clamp(state.Lane + side * STEER * STEP, -_road.HalfWidth, _road.HalfWidth);
        var jump = input.Jump && state.Lift == REST ? JUMP : state.LiftSpeed;
        var vertical = jump - GRAVITY * STEP;
        var lift = Math.Max(REST, state.Lift + vertical * STEP);
        return state with { Distance = distance, Lane = lane, Lift = lift, LiftSpeed = lift > REST ? vertical : REST };
    }

    private static ChaseRide _Start(RoadDefinition road, ChaseRide? saved)
    {
        ArgumentNullException.ThrowIfNull(road);
        var state = saved ?? new(road.Name, REST, REST, REST, REST);
        _Validate(road, state);
        return state;
    }

    private static void _Validate(RoadDefinition road, ChaseRide state)
    {
        if (state.Road != road.Name || !float.IsFinite(state.Distance) || state.Distance < REST || state.Distance > road.Path.Length
            || !float.IsFinite(state.Lane) || Math.Abs(state.Lane) > road.HalfWidth || !float.IsFinite(state.Lift)
            || state.Lift < REST || !float.IsFinite(state.LiftSpeed) || state.Lift == REST && state.LiftSpeed != REST)
            throw new ArgumentException("Invalid chase state for this road.", nameof(state));
    }
}
