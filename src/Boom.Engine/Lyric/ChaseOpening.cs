using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Engine.Lyric;

public sealed class ChaseOpening
{
    private const float REST = 0, ATTACH_REACH = 4;
    public string Movie { get; }
    public string? Music { get; }
    public string Road { get; }
    public Vector3 Destination { get; }

    public ChaseOpening(string movie, string? music, string road, Vector3 destination)
    {
        if (string.IsNullOrWhiteSpace(movie) || string.IsNullOrWhiteSpace(road)
            || !float.IsFinite(destination.X) || !float.IsFinite(destination.Y) || !float.IsFinite(destination.Z))
            throw new InvalidDataException("The opening requires a movie, road and finite destination.");

        Movie = movie;
        Music = music;
        Road = road;
        Destination = destination;
    }

    public RoadChase BeginChase(RoadDefinition road)
    {
        ArgumentNullException.ThrowIfNull(road);
        if (road.Name != Road)
            throw new InvalidDataException($"Expected opening road {Road}, found {road.Name}.");

        var distance = road.Path.NearestDistance(Destination);
        if (Vector3.DistanceSquared(road.Path.At(distance).Position, Destination) > ATTACH_REACH * ATTACH_REACH)
            throw new InvalidDataException("The opening destination is too far from its road.");

        return new(road, new ChaseRide(Road, distance, Lane: REST, Lift: REST, LiftSpeed: REST, Boost: null));
    }

    public void Write(Stream stream) => JsonSerializer.Serialize(stream, this, RoadDefinition.JSON);

    public static ChaseOpening Read(Stream stream) => JsonSerializer.Deserialize<ChaseOpening>(stream, RoadDefinition.JSON)
        ?? throw new InvalidDataException("Expected a chase opening.");
}
