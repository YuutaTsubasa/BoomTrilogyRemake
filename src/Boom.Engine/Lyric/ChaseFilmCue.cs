using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Engine.Lyric;

public sealed class ChaseFilmCue
{
    public string Movie { get; }
    public string? Music { get; }
    public ChaseTrigger Trigger { get; }
    public int DelayTicks { get; }

    public ChaseFilmCue(string movie, string? music, ChaseTrigger trigger, int delayTicks)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(movie);
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentOutOfRangeException.ThrowIfNegative(delayTicks);
        Movie = movie;
        Music = music;
        Trigger = trigger;
        DelayTicks = delayTicks;
    }

    public int? Enter(Vector3 before, Vector3 after, int tick) =>
        !Trigger.Contains(before) && Trigger.Contains(after) ? checked(tick + DelayTicks) : null;

    public static ChaseFilmCue Read(Stream stream) => JsonSerializer.Deserialize<ChaseFilmCue>(stream, RoadDefinition.JSON)
        ?? throw new InvalidDataException("Expected a chase movie cue.");

    public void Write(Stream stream) => JsonSerializer.Serialize(stream, this, RoadDefinition.JSON);
}
