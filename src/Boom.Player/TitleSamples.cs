using System.Buffers.Binary;

namespace Boom.Remake.Player;

internal static class TitleSamples
{
    private readonly record struct Box(long Start, long End);
    private const int EMPTY = 0, NEXT = 1, HEADER = 8, EXTENDED = 16, SIZE_MARKER = 1, TYPE = 4, VALUE = 8, WORD = sizeof(uint);
    private static readonly byte[] MOVIE = "moov"u8.ToArray(), TRACK = "trak"u8.ToArray(), MEDIA = "mdia"u8.ToArray();
    private static readonly byte[] HANDLER = "hdlr"u8.ToArray(), INFO = "minf"u8.ToArray(), TABLE = "stbl"u8.ToArray(), SIZES = "stsz"u8.ToArray();
    private static readonly uint VIDEO = BinaryPrimitives.ReadUInt32BigEndian("vide"u8);

    public static int Count(Stream input)
    {
        var movie = Child(new(EMPTY, input.Length), MOVIE);
        var track = Child(movie, TRACK, IsVideo);
        var media = Child(track, MEDIA);
        var count = Value(Child(Child(Child(media, INFO), TABLE), SIZES));
        return count is > EMPTY and <= int.MaxValue ? (int)count : throw new InvalidDataException("Invalid title video sample count.");

        bool IsVideo(Box trackBox)
        {
            var handler = Child(Child(trackBox, MEDIA), HANDLER);
            return handler.End - handler.Start >= VALUE + WORD && Value(handler) == VIDEO;
        }

        uint Value(Box box)
        {
            if (box.End - box.Start < VALUE + WORD)
                throw new InvalidDataException("Truncated title movie field.");

            input.Position = box.Start + VALUE;
            Span<byte> data = stackalloc byte[WORD];
            input.ReadExactly(data);
            return BinaryPrimitives.ReadUInt32BigEndian(data);
        }

        Box Child(Box parent, byte[] type, Func<Box, bool>? accept = null)
        {
            var position = parent.Start;
            Box found = default;
            Enumerable.InfiniteSequence(EMPTY, NEXT).First(_ =>
            {
                if (parent.End - position < HEADER)
                    throw new InvalidDataException("Missing title movie box.");

                input.Position = position;
                Span<byte> data = stackalloc byte[HEADER];
                input.ReadExactly(data);
                var matches = data[TYPE..].SequenceEqual(type);
                ulong size = BinaryPrimitives.ReadUInt32BigEndian(data);
                var header = HEADER;
                if (size == SIZE_MARKER)
                {
                    if (parent.End - position < EXTENDED)
                        throw new InvalidDataException("Truncated extended title movie box.");

                    input.ReadExactly(data);
                    size = BinaryPrimitives.ReadUInt64BigEndian(data);
                    header = EXTENDED;
                }
                else if (size == EMPTY)
                    size = (ulong)(parent.End - position);

                if (size < (ulong)header || size > (ulong)(parent.End - position))
                    throw new InvalidDataException("Invalid title movie box size.");

                found = new(position + header, position + (long)size);
                position = found.End;
                return matches && (accept == null || accept(found));
            });
            return found;
        }
    }
}
