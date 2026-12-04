using System.Collections.Immutable;
using System.Text.Json;

namespace Boom.Remake.Engine.Lyric;

public sealed record ChaseStoryState(ChaseSegment Rider, int Tick, string? Movie, string? Music,
    ImmutableArray<string> Played, ImmutableSortedDictionary<string, int> Scheduled, string? ExitMovie, int ExitAt, bool Arrived)
{
    public void Write(Stream output) => JsonSerializer.Serialize(output, this, RoadDefinition.JSON);

    public static ChaseStoryState Read(Stream input) => JsonSerializer.Deserialize<ChaseStoryState>(input, RoadDefinition.JSON)
        ?? throw new InvalidDataException("Missing opening story state.");
}
