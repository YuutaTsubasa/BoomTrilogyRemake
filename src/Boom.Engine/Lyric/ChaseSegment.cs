using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[JsonDerivedType(typeof(ChaseSegment.Riding), "road")]
[JsonDerivedType(typeof(ChaseSegment.Flying), "flight")]
public abstract record ChaseSegment
{
    public sealed record Riding(ChaseRide Ride) : ChaseSegment;
    public sealed record Flying(Vector3 Start, int Frame) : ChaseSegment;

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, RoadDefinition.JSON);

    public static ChaseSegment Read(Stream input) => JsonSerializer.Deserialize<ChaseSegment>(input, RoadDefinition.JSON)
        ?? throw new InvalidDataException("Missing opening chase state.");
}
