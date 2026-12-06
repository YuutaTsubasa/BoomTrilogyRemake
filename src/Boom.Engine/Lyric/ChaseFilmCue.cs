using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Engine.Lyric;

public sealed class ChaseFilmCue
{
    private const int NEXT_TICK = 1;
    public string Movie { get; }
    public string? Music { get; }
    public ChaseTrigger Trigger { get; }
    public int DelayTicks { get; }
    public ChaseArrival? Arrival { get; }
    public Vector3? Resume { get; }

    public ChaseFilmCue(string movie, string? music, ChaseTrigger trigger, int delayTicks, ChaseArrival? arrival = null, Vector3? resume = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(movie);
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentOutOfRangeException.ThrowIfNegative(delayTicks);
        if (arrival is {} landing && (string.IsNullOrWhiteSpace(landing.Hero) || !float.IsFinite(landing.Position.X)
            || !float.IsFinite(landing.Position.Y) || !float.IsFinite(landing.Position.Z) || !float.IsFinite(landing.Heading) || landing.DelayTicks < NEXT_TICK))
            throw new InvalidDataException("Invalid chase arrival.");

        if (resume is {} beam && (arrival != null || !float.IsFinite(beam.X) || !float.IsFinite(beam.Y) || !float.IsFinite(beam.Z)))
            throw new InvalidDataException("Invalid place to resume the chase.");

        Movie = movie;
        Music = music;
        Trigger = trigger;
        DelayTicks = delayTicks;
        Arrival = arrival;
        Resume = resume;
    }

    public int? Enter(Vector3 before, Vector3 after, int tick) =>
        !Trigger.Contains(before) && Trigger.Contains(after) ? checked(tick + DelayTicks) : null;

    public static ChaseFilmCue Read(Stream stream) => JsonSerializer.Deserialize(stream, LyricJsonContext.CONFIGURED.ChaseFilmCue)
        ?? throw new InvalidDataException("Expected a chase movie cue.");

    public void Write(Stream stream) => JsonSerializer.Serialize(stream, this, LyricJsonContext.CONFIGURED.ChaseFilmCue);
}
