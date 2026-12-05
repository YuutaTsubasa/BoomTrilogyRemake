using System.Collections.Immutable;

namespace Boom.Remake.Assets;

public readonly record struct MovieCaption(int StartMilliseconds, int EndMilliseconds, string Speaker, string Text, uint? ColorRgb = null);

public static class HandheldMovieCaptions
{
    private const string SUBTITLE = "Subtitle", TIME = "Time", DURATION = "Duration", STRING = "String", SPEAKER = "Speaker", PREFIX = "$";
    private const int FIRST = 0, MILLISECONDS = 1000;
    private static readonly uint KIND = HandheldNameHash.Compute(SUBTITLE);

    public static ImmutableArray<MovieCaption> Read(IReadOnlyList<HandheldScriptNode> roots, HandheldStringTable strings)
    {
        var cues = roots.SelectMany(root => root.Children).Where(node => node.Kind == KIND)
            .Select(Caption).OrderBy(cue => cue.StartMilliseconds).ToImmutableArray();
        if (cues.IsEmpty)
            throw new InvalidDataException("The movie script has no subtitle cues.");

        return cues;

        MovieCaption Caption(HandheldScriptNode node)
        {
            var start = Seconds(TIME);
            var duration = Seconds(DURATION);
            var begin = _Milliseconds(start);
            var end = _Milliseconds(start + duration);
            if (begin >= end)
                throw new InvalidDataException("The movie subtitle duration is empty.");

            var key = Required(STRING);
            var text = strings.Resolve(PREFIX + key, string.Empty);
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidDataException($"Missing movie subtitle string {key}.");

            return new(begin, end, Required(SPEAKER), text);

            string Required(string name) => node.Attribute(name)?.Text is { Length: > FIRST } value ? value
                : throw new InvalidDataException($"Missing movie subtitle {name}.");

            double Seconds(string name) => node.Attribute(name)?.ReadSingle() is float value && float.IsFinite(value) && value >= FIRST
                ? value : throw new InvalidDataException($"Invalid movie subtitle {name}.");
        }
    }

    public static MovieCaption? At(IReadOnlyList<MovieCaption> cues, TimeSpan elapsed) =>
        cues.Where(cue => cue.StartMilliseconds <= elapsed.TotalMilliseconds && elapsed.TotalMilliseconds < cue.EndMilliseconds)
            .Select(cue => (MovieCaption?)cue).LastOrDefault();

    private static int _Milliseconds(double seconds)
    {
        var value = Math.Round(seconds * MILLISECONDS, MidpointRounding.AwayFromZero);
        return value <= int.MaxValue ? (int)value : throw new InvalidDataException("The movie subtitle time exceeds the supported interval.");
    }
}
