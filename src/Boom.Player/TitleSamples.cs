using System.Buffers.Binary;

namespace Boom.Remake.Player;

internal static class TitleSamples
{
    private const int EMPTY = 0, NEXT = 1;
    private const int HEADER = 8, EXTENDED = 16, SIZE_MARKER = 1, TYPE = 4, COUNT = 8, PREFIX = 12;

    private static readonly byte[] MOVIE = "moov"u8.ToArray();
    private static readonly byte[] TRACK = "trak"u8.ToArray();
    private static readonly byte[] MEDIA = "mdia"u8.ToArray();
    private static readonly byte[] HANDLER = "hdlr"u8.ToArray();
    private static readonly byte[] VIDEO = "vide"u8.ToArray();
    private static readonly byte[] INFO = "minf"u8.ToArray();
    private static readonly byte[] TABLE = "stbl"u8.ToArray();
    private static readonly byte[] SIZES = "stsz"u8.ToArray();

    public static int Count(ReadOnlyMemory<byte> clip)
    {
        var track = _Child(_Child(clip, MOVIE), TRACK, _IsVideo);
        var media = _Child(track, MEDIA);
        var sizes = _Child(_Child(_Child(media, INFO), TABLE), SIZES);
        if (sizes.Length < PREFIX || BinaryPrimitives.ReadInt32BigEndian(sizes.Span[COUNT..]) <= EMPTY)
            throw new InvalidDataException("Missing title video samples.");

        return BinaryPrimitives.ReadInt32BigEndian(sizes.Span[COUNT..]);
    }

    private static bool _IsVideo(ReadOnlyMemory<byte> track)
    {
        var handler = _Child(_Child(track, MEDIA), HANDLER);
        return handler.Length >= PREFIX && handler.Span[COUNT..].StartsWith(VIDEO);
    }

    private static ReadOnlyMemory<byte> _Child(ReadOnlyMemory<byte> parent, byte[] type, Func<ReadOnlyMemory<byte>, bool>? accept = null)
    {
        var offset = EMPTY;
        Enumerable.InfiniteSequence(EMPTY, NEXT).First(_ =>
        {
            var rest = parent.Span[offset..];
            if (rest.Length < HEADER)
                throw new InvalidDataException("Missing title movie box.");

            var size = (ulong)BinaryPrimitives.ReadUInt32BigEndian(rest);
            var header = HEADER;
            if (size == SIZE_MARKER)
            {
                if (rest.Length < EXTENDED)
                    throw new InvalidDataException("Truncated title movie box.");

                size = BinaryPrimitives.ReadUInt64BigEndian(rest[HEADER..]);
                header = EXTENDED;
            }
            else if (size == EMPTY)
                size = (ulong)rest.Length;

            if (size < (ulong)header || size > (ulong)rest.Length)
                throw new InvalidDataException("Invalid title movie box size.");

            var payload = parent.Slice(offset + header, (int)size - header);
            if (rest[TYPE..HEADER].SequenceEqual(type) && (accept == null || accept(payload)))
            {
                parent = payload;
                return true;
            }

            offset += (int)size;
            return false;
        });
        return parent;
    }
}
