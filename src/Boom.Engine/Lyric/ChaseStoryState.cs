using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[method: JsonConstructor]
public readonly record struct ChaseStoryState(ChaseSegment Rider, int Tick, string? Movie, string? Music,
    ImmutableArray<string> Played, ImmutableSortedDictionary<string, int> Scheduled, string? ExitMovie, int ExitAt, bool Arrived,
    [property: JsonConverter(typeof(ChaseStoryState.RingNames))] ImmutableSortedSet<string> Rings, int RingCount, ChaseCamera? Camera,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Tip,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<int> TipHides,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ImmutableSortedDictionary<string, int>? Sequences)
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

    public const int STARTING_RINGS = 20, NO_RINGS = 0;

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, RoadDefinition.JSON);

    public ChaseStoryState Collect(ImmutableSortedSet<string> rings) =>
        this with { Rings = rings, RingCount = checked(RingCount + rings.Except(Rings).Count) };

    public ChaseStoryState Lose(int rings) => rings >= NO_RINGS ? this with { RingCount = RingCount - Math.Min(rings, RingCount) }
        : throw new ArgumentOutOfRangeException(nameof(rings), "A loss cannot be negative.");

    public static ChaseStoryState Read(Stream input)
    {
        var node = JsonNode.Parse(input) as JsonObject ?? throw new InvalidDataException("Missing opening story state.");
        var counted = node.ContainsKey(_Name(nameof(RingCount)));
        var hidden = node.ContainsKey(_Name(nameof(TipHides)));
        node.TryAdd(_Name(nameof(Rings)), new JsonArray());
        node.TryAdd(_Name(nameof(RingCount)), NO_RINGS);
        node.TryAdd(_Name(nameof(Camera)), null);
        node.TryAdd(_Name(nameof(Tip)), null);
        node.TryAdd(_Name(nameof(TipHides)), new JsonArray());
        node.TryAdd(_Name(nameof(Sequences)), null);
        ChaseSegment.Fill(node[_Name(nameof(Rider))]);
        var state = node.Deserialize<ChaseStoryState?>(RoadDefinition.JSON) ?? throw new InvalidDataException("Missing opening story state.");
        state = hidden ? state : state with { TipHides = default };
        return counted ? state : state with { RingCount = STARTING_RINGS + state.Rings.Count };
    }

    private static string _Name(string property) => JsonNamingPolicy.CamelCase.ConvertName(property);
}
