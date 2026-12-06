using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

public sealed class RoadDefinition
{
    private sealed class Coordinates : JsonConverter<Vector3>
    {
        public override Vector3 Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            JsonSerializer.Deserialize(ref reader, LyricJsonContext.CONFIGURED.SingleArray) is [var x, var y, var z] ? new(x, y, z)
                : throw new JsonException("Road coordinates require three numbers.");

        public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(value.X);
            writer.WriteNumberValue(value.Y);
            writer.WriteNumberValue(value.Z);
            writer.WriteEndArray();
        }
    }

    private const float ZERO_WIDTH = 0;
    internal static readonly JsonSerializerOptions JSON = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        Converters = { new Coordinates() }
    };

    public string Name { get; }
    public float HalfWidth { get; }
    public ImmutableArray<RoadControlPoint> Points { get; }
    [JsonIgnore]
    public RoadPath Path { get; }

    public RoadDefinition(string name, float halfWidth, ImmutableArray<RoadControlPoint> points)
    {
        if (string.IsNullOrWhiteSpace(name) || !float.IsFinite(halfWidth) || halfWidth <= ZERO_WIDTH || points.IsDefault)
            throw new InvalidDataException("A road requires a name, a positive half-width and control points.");

        Name = name;
        HalfWidth = halfWidth;
        Points = points;
        try
        {
            Path = new(points);
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException)
        {
            throw new InvalidDataException($"Invalid road geometry in {name}.", ex);
        }
    }

    public static RoadDefinition Read(Stream stream) => JsonSerializer.Deserialize(stream, LyricJsonContext.CONFIGURED.RoadDefinition)
        ?? throw new InvalidDataException("Expected a road definition.");

    public void Write(Stream stream) => JsonSerializer.Serialize(stream, this, LyricJsonContext.CONFIGURED.RoadDefinition);
}
