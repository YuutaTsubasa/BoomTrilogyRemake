namespace Boom.Remake.Assets.WiiU;

public static class CryPayload
{
    private const int START = 0, ONE = 1, MATCH = 64, RADIX = 128, MIN_MATCH = 3, SINGLE_BYTE = RADIX - ONE;
    private const int PREFLIGHT_RATIO = 1024;

    public static ReadOnlyMemory<byte> Decode(this CryArchiveEntry entry)
    {
        if (!entry.Compressed)
            return entry.Stored.Length == entry.ExpandedLength ? entry.Stored : throw new InvalidDataException("Invalid raw CryEngine length.");

        if (entry.ExpandedLength < START)
            throw new InvalidDataException("Negative CryEngine payload length.");

        if (entry.ExpandedLength > (long)entry.Stored.Length * PREFLIGHT_RATIO)
            _Expand(entry, null);

        var result = new byte[entry.ExpandedLength];
        _Expand(entry, result);
        return result;
    }

    private static void _Expand(CryArchiveEntry entry, byte[]? destination)
    {
        var source = entry.Stored;
        var offset = START;
        var written = Enumerable.Range(START, source.Length).TakeWhile(_ => offset < source.Length).Aggregate(START, (position, _) =>
        {
            var token = source.Span[offset++];
            var length = _Integer(source, ref offset, token, token % MATCH);
            return token % RADIX < MATCH
                ? _Literal(entry, destination, ref offset, position, length)
                : _Match(entry, destination, ref offset, position, length);
        });
        if (written != entry.ExpandedLength)
            throw new InvalidDataException("Short CryEngine payload.");
    }

    private static int _Literal(CryArchiveEntry entry, byte[]? destination, ref int offset, int position, int length)
    {
        var source = entry.Stored;
        if (length > entry.ExpandedLength - position || length > source.Length - offset)
            throw new InvalidDataException("Truncated or oversized CryEngine literal.");

        if (destination != null)
            source.Span.Slice(offset, length).CopyTo(destination.AsSpan(position));

        offset += length;
        return position + length;
    }

    private static int _Match(CryArchiveEntry entry, byte[]? destination, ref int offset, int position, int length)
    {
        var source = entry.Stored;
        if (length > entry.ExpandedLength - position - MIN_MATCH || offset == source.Length)
            throw new InvalidDataException("Invalid CryEngine match length or missing distance.");

        length += MIN_MATCH;
        var first = source.Span[offset++];
        var distance = _Integer(source, ref offset, first, first % RADIX);
        if (distance == START || distance > position)
            throw new InvalidDataException("CryEngine match precedes the decoded payload.");

        if (destination != null)
            _CopyMatch(destination, position, distance, length);

        return position + length;
    }

    private static int _Integer(ReadOnlyMemory<byte> source, ref int offset, int first, int value)
    {
        if (first < RADIX)
            return value;

        var end = source.Span[offset..].IndexOfAnyInRange(byte.MinValue, (byte)SINGLE_BYTE);
        if (end < START)
            throw new InvalidDataException("Unterminated CryEngine integer.");

        var start = offset;
        offset += end + ONE;
        return Enumerable.Range(start, end + ONE).Aggregate(value, (current, index) =>
            current <= int.MaxValue / RADIX ? current * RADIX + source.Span[index] % RADIX
                : throw new InvalidDataException("CryEngine integer exceeds the supported payload length."));
    }

    private static void _CopyMatch(Span<byte> output, int position, int distance, int length)
    {
        var count = Math.Min(distance, length);
        output.Slice(position - distance, count).CopyTo(output[position..]);
        if (count == length)
            return;

        _CopyMatch(output, position + count, distance + count, length - count);
    }
}
