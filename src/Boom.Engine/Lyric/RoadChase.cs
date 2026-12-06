using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public sealed class RoadChase : Simulation<ChaseRide, ChaseInput>
{
    public const int HERTZ = 60;
    private const float REST = 0, FULL = 1, STEP = FULL / HERTZ;
    private const float SPEED = 23, STEER = 10, JUMP = 9, GRAVITY = 25, PAD_REACH = 3;
    private readonly RoadDefinition _road;
    private readonly ImmutableArray<(float Distance, ChaseBoostPad Pad)> _pads;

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

    public RoadChase(RoadDefinition road, ChaseRide? saved = null, IEnumerable<ChaseBoostPad>? pads = null) : base(_Start(road, saved))
    {
        _road = road;
        var all = (pads ?? []).ToArray();
        if (all.Any(pad => !pad.Valid))
            throw new InvalidDataException("Invalid chase boost pad.");

        _pads = all.Select(pad => (Distance: road.Path.NearestDistance(pad.Position), Pad: pad))
            .Where(entry => Vector3.DistanceSquared(road.Path.At(entry.Distance).Position, entry.Pad.Position) <= PAD_REACH * PAD_REACH)
            .OrderBy(entry => entry.Distance).ToImmutableArray();
    }

    public static float SpeedOf(ChaseRide state) => state.Boost?.Speed ?? SPEED;

    public override ChaseRide Advance(ChaseRide state, ChaseInput input)
    {
        _Validate(_road, state);
        if (!float.IsFinite(input.Side))
            throw new ArgumentOutOfRangeException(nameof(input));

        if (state.Distance == _road.Path.Length)
            return state;

        var distance = Math.Min(_road.Path.Length, state.Distance + SpeedOf(state) * STEP);
        var boost = _Boost(state, distance);
        var side = Math.Clamp(input.Side, -FULL, FULL);
        var lane = Math.Clamp(state.Lane + side * STEER * STEP, -_road.HalfWidth, _road.HalfWidth);
        var jump = input.Jump && state.Lift == REST ? JUMP : state.LiftSpeed;
        var vertical = jump - GRAVITY * STEP;
        var lift = Math.Max(REST, state.Lift + vertical * STEP);
        return state with { Distance = distance, Lane = lane, Lift = lift, LiftSpeed = lift > REST ? vertical : REST, Boost = boost };
    }

    private ChaseBoost? _Boost(ChaseRide state, float distance)
    {
        var crossed = _pads.Where(entry => entry.Distance > state.Distance && entry.Distance <= distance).Select(entry => (ChaseBoostPad?)entry.Pad).LastOrDefault();
        var boost = crossed is {} pad ? new ChaseBoost(SpeedOf(state), pad.Speed, pad.Seconds, pad.Acceleration) : state.Boost;
        return boost is {} active ? _Ease(active) : null;
    }

    private static ChaseBoost? _Ease(ChaseBoost boost)
    {
        var holding = boost.Seconds > REST;
        var target = holding ? boost.Target : SPEED;
        var step = boost.Acceleration * STEP;
        var speed = boost.Speed < target ? Math.Min(target, boost.Speed + step) : Math.Max(target, boost.Speed - step);
        if (!holding && speed == SPEED)
            return null;

        return boost with { Speed = speed, Seconds = Math.Max(REST, boost.Seconds - STEP) };
    }

    private static ChaseRide _Start(RoadDefinition road, ChaseRide? saved)
    {
        ArgumentNullException.ThrowIfNull(road);
        var state = saved ?? new ChaseRide(road.Name, REST, Lane: REST, Lift: REST, LiftSpeed: REST, Boost: null);
        _Validate(road, state);
        return state;
    }

    private static void _Validate(RoadDefinition road, ChaseRide state)
    {
        if (state.Road != road.Name || !float.IsFinite(state.Distance) || state.Distance < REST || state.Distance > road.Path.Length
            || !float.IsFinite(state.Lane) || Math.Abs(state.Lane) > road.HalfWidth || !float.IsFinite(state.Lift)
            || state.Lift < REST || !float.IsFinite(state.LiftSpeed) || state.Lift == REST && state.LiftSpeed != REST || state.Boost is { Valid: false })
            throw new ArgumentException("Invalid chase state for this road.", nameof(state));
    }
}
