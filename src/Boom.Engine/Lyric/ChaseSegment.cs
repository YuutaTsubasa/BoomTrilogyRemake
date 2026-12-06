using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[JsonConverter(typeof(ChaseSegment.SaveConverter))]
public union ChaseSegment(ChaseSegment.Riding, ChaseSegment.Flying)
{
    [JsonDerivedType(typeof(Riding), "road")]
    [JsonDerivedType(typeof(Flying), "flight")]
    private interface ISavedCase
    {
        ChaseSegment Restore();
    }

    [method: JsonConstructor]
    public readonly record struct Riding(ChaseRide Ride) : ISavedCase
    {
        ChaseSegment ISavedCase.Restore() => this;
    }

    [method: JsonConstructor]
    public readonly record struct Flying(Vector3 Start, int Frame) : ISavedCase
    {
        ChaseSegment ISavedCase.Restore() => this;
    }

    private sealed class SaveConverter : JsonConverter<ChaseSegment>
    {
        public override ChaseSegment Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            JsonSerializer.Deserialize<ISavedCase>(ref reader, options)?.Restore()
                ?? throw new InvalidDataException("Missing opening chase state.");

        public override void Write(Utf8JsonWriter writer, ChaseSegment value, JsonSerializerOptions options)
        {
            ISavedCase payload = value switch
            {
                Riding riding => riding,
                Flying flying => flying,
                null => throw new InvalidDataException("Missing opening chase state.")
            };
            JsonSerializer.Serialize(writer, payload, options);
        }
    }

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, RoadDefinition.JSON);

    public static ChaseSegment Read(Stream input) =>
        (Fill(JsonNode.Parse(input)) ?? throw new InvalidDataException("Missing opening chase state.")).Deserialize<ChaseSegment>(RoadDefinition.JSON);

    internal static JsonNode? Fill(JsonNode? segment)
    {
        if (segment is JsonObject { } saved && saved[JsonNamingPolicy.CamelCase.ConvertName(nameof(Riding.Ride))] is JsonObject ride)
            ride.TryAdd(JsonNamingPolicy.CamelCase.ConvertName(nameof(ChaseRide.Boost)), null);

        return segment;
    }
}
