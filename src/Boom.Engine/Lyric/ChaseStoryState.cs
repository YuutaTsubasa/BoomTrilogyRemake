using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[method: JsonConstructor]
public readonly record struct ChaseStoryState(ChaseSegment Rider, int Tick, string? Movie, string? Music,
    ImmutableArray<string> Played, ImmutableSortedDictionary<string, int> Scheduled, string? ExitMovie, int ExitAt, bool Arrived)
{
    private sealed class RingNames : JsonConverter<ImmutableSortedSet<string>>
    {
        public override ImmutableSortedSet<string> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            var names = JsonSerializer.Deserialize<string[]>(ref reader, options);
            return names != null && !names.Any(string.IsNullOrWhiteSpace) ? names.ToImmutableSortedSet(StringComparer.Ordinal)
                : throw new JsonException("Expected named ring identifiers.");
        }

        public override void Write(Utf8JsonWriter writer, ImmutableSortedSet<string> value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value.WithComparer(StringComparer.Ordinal).ToArray(), options);
    }

    [JsonConverter(typeof(RingNames))]
    public ImmutableSortedSet<string> Rings { get; init; } = ImmutableSortedSet.Create<string>(StringComparer.Ordinal);

    public ChaseCamera? Camera { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Tip { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public ImmutableArray<int> TipHides { get; init; }

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, RoadDefinition.JSON);

    public static ChaseStoryState Read(Stream input) => JsonSerializer.Deserialize<ChaseStoryState?>(input, RoadDefinition.JSON)
        ?? throw new InvalidDataException("Missing opening story state.");
}
