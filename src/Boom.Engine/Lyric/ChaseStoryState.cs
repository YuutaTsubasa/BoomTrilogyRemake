using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[method: JsonConstructor]
public readonly record struct ChaseStoryState(ChaseSegment Rider, int Tick, string? Movie, string? Music,
    ImmutableArray<string> Played, ImmutableSortedDictionary<string, int> Scheduled, string? ExitMovie, int ExitAt, bool Arrived,
    ImmutableSortedSet<string>? Rings = null, int RingCount = ChaseStoryState.STARTING_RINGS, ChaseCamera? Camera = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Tip = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> TipHides = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ImmutableSortedDictionary<string, int>? Sequences = null)
{
    internal sealed class RingNames : JsonConverter<ImmutableSortedSet<string>>
    {
        public override ImmutableSortedSet<string> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            var names = JsonSerializer.Deserialize(ref reader, LyricJsonContext.CONFIGURED.StringArray);
            return names != null && !names.Any(string.IsNullOrWhiteSpace) ? names.ToImmutableSortedSet(StringComparer.Ordinal)
                : throw new JsonException("Expected named ring identifiers.");
        }

        public override void Write(Utf8JsonWriter writer, ImmutableSortedSet<string> value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize(writer, value.WithComparer(StringComparer.Ordinal).ToArray(), LyricJsonContext.CONFIGURED.StringArray);
    }

    public const int STARTING_RINGS = 20, NO_RINGS = 0;

    [JsonConverter(typeof(RingNames))]
    public ImmutableSortedSet<string> Rings { get; init; } = Rings ?? ImmutableSortedSet.Create<string>(StringComparer.Ordinal);

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, LyricJsonContext.CONFIGURED.ChaseStoryState);

    public ChaseStoryState Collect(ImmutableSortedSet<string> rings) =>
        this with { Rings = rings, RingCount = checked(RingCount + rings.Except(Rings).Count) };

    public ChaseStoryState Lose(int rings) => rings >= NO_RINGS ? this with { RingCount = RingCount - Math.Min(rings, RingCount) }
        : throw new ArgumentOutOfRangeException(nameof(rings), "A loss cannot be negative.");

    public static ChaseStoryState Read(Stream input)
    {
        var node = JsonNode.Parse(input) as JsonObject ?? throw new InvalidDataException("Missing opening story state.");
        if (node.TryGetPropertyValue(JsonNamingPolicy.CamelCase.ConvertName(nameof(Rings)), out var rings) && rings == null)
            throw new InvalidDataException("Opening story state has no ring history.");

        var state = node.Deserialize(LyricJsonContext.CONFIGURED.NullableChaseStoryState) ?? throw new InvalidDataException("Missing opening story state.");
        return node.ContainsKey(JsonNamingPolicy.CamelCase.ConvertName(nameof(RingCount))) ? state
            : state with { RingCount = STARTING_RINGS + state.Rings.Count };
    }
}
