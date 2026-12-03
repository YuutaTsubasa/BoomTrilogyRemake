using System.Buffers.Binary;
using System.Collections.Immutable;
using Boom.Remake.IO;

namespace Boom.Remake.Assets;

public static class HandheldCaptionColors
{
    private const string PREFIX = "Movie.SubtitleColor.", NAME = "Name", VALUE = "Value";
    private const int RGBA_BYTES = 4, ALPHA_BITS = 8, RGB_BITS = 24;

    public static ImmutableArray<MovieCaption> Apply(IReadOnlyList<MovieCaption> captions, IReadOnlyList<HandheldScriptNode> tuning)
    {
        var colors = new Dictionary<string, uint>(StringComparer.Ordinal);
        Array.ForEach(tuning.SelectMany(root => root.Descendants().Prepend(root)).ToArray(), node =>
        {
            if (node.Attribute(NAME)?.Text is not string key || !key.StartsWith(PREFIX, StringComparison.Ordinal))
                return;

            var speaker = key[PREFIX.Length..];
            var value = node.Attribute(VALUE);
            if (value == null || value.Bytes.Length != RGBA_BYTES || value.Bytes.Last() != byte.MaxValue)
                throw new InvalidDataException($"Expected an opaque RGBA movie subtitle color for {speaker}.");

            var rgb = BitHelper.ReadField(BinaryPrimitives.ReadUInt32BigEndian(value.Bytes.AsSpan()), ALPHA_BITS, RGB_BITS);
            if (!colors.TryAdd(speaker, rgb))
                throw new InvalidDataException($"Duplicate movie subtitle color for {speaker}.");
        });
        return captions.Select(cue => colors.TryGetValue(cue.Speaker, out var color)
            ? cue with { ColorRgb = color } : throw new InvalidDataException($"Missing movie subtitle color for {cue.Speaker}.")).ToImmutableArray();
    }
}
