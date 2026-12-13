using System.Buffers.Binary;

namespace Boom.Remake.Player;

internal sealed class MovieTracks(Stream input)
{
    private readonly record struct Box(long Start, long End);
    private const int EMPTY = 0, NEXT = 1, HEADER = 8, EXTENDED = 16, SIZE_MARKER = 1, TYPE = 4, VALUE = 8, WORD = sizeof(uint);
    private static readonly byte[] MOVIE = "moov"u8.ToArray(), TRACK = "trak"u8.ToArray(), MEDIA = "mdia"u8.ToArray();
    private static readonly byte[] HANDLER = "hdlr"u8.ToArray(), INFO = "minf"u8.ToArray(), TABLE = "stbl"u8.ToArray(), SIZES = "stsz"u8.ToArray();
    private static readonly uint VIDEO = BinaryPrimitives.ReadUInt32BigEndian("vide"u8);
    private static readonly uint AUDIO = BinaryPrimitives.ReadUInt32BigEndian("soun"u8);

    public bool HasAudio(int index) => _Track(AUDIO, index).HasValue;

    public int VideoSampleCount()
    {
        var track = _Track(VIDEO) ?? throw new InvalidDataException("Missing title video track.");
        var media = _Child(track, MEDIA);
        var count = _Value(_Child(_Child(_Child(media, INFO), TABLE), SIZES));
        return count is > EMPTY and <= int.MaxValue ? (int)count : throw new InvalidDataException("Invalid title video sample count.");
    }

    private Box? _Track(uint kind, int index = EMPTY)
    {
        var movie = _Child(new(EMPTY, input.Length), MOVIE);
        return _Find(movie, TRACK, track =>
        {
            var handler = _Child(_Child(track, MEDIA), HANDLER);
            if (kind == VIDEO && handler.End - handler.Start < VALUE + WORD || _Value(handler) != kind)
                return false;

            return index-- == EMPTY;
        });
    }

    private uint _Value(Box box)
    {
        if (box.End - box.Start < VALUE + WORD)
            throw new InvalidDataException("Truncated title movie field.");

        input.Position = box.Start + VALUE;
        Span<byte> data = stackalloc byte[WORD];
        input.ReadExactly(data);
        return BinaryPrimitives.ReadUInt32BigEndian(data);
    }

    private Box _Child(Box parent, byte[] type) =>
        _Find(parent, type) ?? throw new InvalidDataException("Missing movie box.");

    private (ulong Size, int Header) _Size(Box parent, long position, Span<byte> data)
    {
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

        return (size, header);
    }

    private Box? _Find(Box parent, byte[] type, Func<Box, bool>? accept = null)
    {
        var position = parent.Start;
        Box? found = null;
        Enumerable.InfiniteSequence(EMPTY, NEXT).First(_ =>
        {
            if (position == parent.End)
                return true;

            if (parent.End - position < HEADER)
                throw new InvalidDataException("Missing title movie box.");

            input.Position = position;
            Span<byte> data = stackalloc byte[HEADER];
            input.ReadExactly(data);
            var matches = data[TYPE..].SequenceEqual(type);
            var (size, header) = _Size(parent, position, data);
            var child = new Box(position + header, position + (long)size);
            position = child.End;
            if (!matches || accept != null && !accept(child))
                return false;

            found = child;
            return true;
        });
        return found;
    }
}
