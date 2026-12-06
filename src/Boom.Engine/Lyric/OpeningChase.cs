using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public sealed class OpeningChase : Simulation<ChaseSegment, ChaseInput>
{
    private const int FIRST_AIR_FRAME = 1, NEXT = 1;
    private const float REST = 0, LANDING_REACH = 3;
    private readonly RoadDefinition _first;
    private readonly RoadDefinition _second;
    private readonly RoadChase _firstRide;
    private readonly RoadChase _secondRide;
    private readonly ChaseLaunchPad _pad;
    private readonly ChaseSegment.Riding _landing;

    public Vector3 Feet => FeetAt(State);
    public bool AtRoadEnd => State is ChaseSegment.Riding riding && riding.Ride.Distance == _Road(riding.Ride).Path.Length;

    public OpeningChase(ChaseOpening opening, RoadDefinition first, ChaseLaunchPad pad, RoadDefinition second, ChaseSegment? saved = null,
        IEnumerable<ChaseBoostPad>? boosts = null)
        : base(saved ?? new ChaseSegment.Riding((opening ?? throw new ArgumentNullException(nameof(opening))).BeginChase(first).State))
    {
        ArgumentNullException.ThrowIfNull(opening);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(pad);
        ArgumentNullException.ThrowIfNull(second);
        if (first.Name != opening.Road || first.Name == second.Name)
            throw new InvalidDataException("Expected two distinct roads starting with the opening destination.");

        _first = first;
        _second = second;
        var pads = (boosts ?? []).ToArray();
        _firstRide = new(first, null, pads);
        _secondRide = new(second, null, pads);
        _pad = pad;
        var distance = second.Path.NearestDistance(pad.Target);
        if (Vector3.DistanceSquared(second.Path.At(distance).Position, pad.Target) > LANDING_REACH * LANDING_REACH)
            throw new InvalidDataException("The jump target is too far from its landing road.");

        _landing = new(new ChaseRide(second.Name, distance, Lane: REST, Lift: REST, LiftSpeed: REST, Boost: null));
        _ = FeetAt(State);
    }

    public Vector3 FeetAt(ChaseSegment state) => state switch
    {
        ChaseSegment.Riding riding => _Runner(riding.Ride).FeetAt(riding.Ride),
        ChaseSegment.Flying flying => _Flight(flying).At(flying.Frame),
        null => throw new ArgumentException("Missing opening chase segment.", nameof(state))
    };

    public ChaseSegment Resume(Vector3 point)
    {
        var road = new[] { _first, _second }.Select(road => (Road: road, Distance: road.Path.NearestDistance(point)))
            .MinBy(pair => Vector3.DistanceSquared(pair.Road.Path.At(pair.Distance).Position, point));
        if (Vector3.DistanceSquared(road.Road.Path.At(road.Distance).Position, point) > LANDING_REACH * LANDING_REACH)
            throw new InvalidDataException("The place to resume the chase is too far from both roads.");

        return new ChaseSegment.Riding(new ChaseRide(road.Road.Name, road.Distance, Lane: REST, Lift: REST, LiftSpeed: REST, Boost: null));
    }

    public Vector3? RoadForwardAt(ChaseSegment state) => state is ChaseSegment.Riding riding ? _Runner(riding.Ride).ForwardAt(riding.Ride) : null;

    public override ChaseSegment Advance(ChaseSegment state, ChaseInput input) => state switch
    {
        ChaseSegment.Flying flying => flying.Frame == _Flight(flying).Frames ? _landing : flying with { Frame = flying.Frame + NEXT },
        ChaseSegment.Riding riding => _AdvanceRide(riding.Ride, input),
        null => throw new ArgumentException("Missing opening chase segment.", nameof(state))
    };

    private ChaseSegment _AdvanceRide(ChaseRide ride, ChaseInput input)
    {
        var runner = _Runner(ride);
        if (ride.Road == _first.Name)
        {
            var feet = runner.FeetAt(ride);
            if (_pad.Launch(feet) != null)
                return new ChaseSegment.Flying(feet, FIRST_AIR_FRAME);
        }

        return new ChaseSegment.Riding(runner.Advance(ride, input));
    }

    private RoadDefinition _Road(ChaseRide? ride) => ride?.Road == _first.Name
        ? _first
        : ride?.Road == _second.Name
            ? _second
            : throw new InvalidDataException("The saved ride refers to another road.");

    private RoadChase _Runner(ChaseRide ride) => _Road(ride) == _first ? _firstRide : _secondRide;

    private ChaseFlight _Flight(ChaseSegment.Flying flying)
    {
        var flight = _pad.Launch(flying.Start);
        return flight != null && flying.Frame >= FIRST_AIR_FRAME && flying.Frame <= flight.Frames ? flight
            : throw new InvalidDataException("Invalid saved opening flight.");
    }
}
