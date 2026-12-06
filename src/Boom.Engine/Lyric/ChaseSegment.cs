using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[JsonConverter(typeof(ChaseSegment.SaveConverter))]
public union ChaseSegment(ChaseSegment.Riding, ChaseSegment.Flying)
{
    [JsonDerivedType(typeof(Riding), "road")]
    [JsonDerivedType(typeof(Flying), "flight")]
    internal interface ISavedCase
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

    internal sealed class SaveConverter : JsonConverter<ChaseSegment>
    {
        public override ChaseSegment Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            JsonSerializer.Deserialize(ref reader, LyricJsonContext.CONFIGURED.ISavedCase)?.Restore()
                ?? throw new InvalidDataException("Missing opening chase state.");

        public override void Write(Utf8JsonWriter writer, ChaseSegment value, JsonSerializerOptions options)
        {
            ISavedCase payload = value switch
            {
                Riding riding => riding,
                Flying flying => flying,
                null => throw new InvalidDataException("Missing opening chase state.")
            };
            JsonSerializer.Serialize(writer, payload, LyricJsonContext.CONFIGURED.ISavedCase);
        }
    }

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, LyricJsonContext.CONFIGURED.ChaseSegment);

    public static ChaseSegment Read(Stream input) => JsonSerializer.Deserialize(input, LyricJsonContext.CONFIGURED.ChaseSegment);
}
