using System.Buffers.Binary;
using System.Text;

namespace Boom.Remake.Assets.WiiU;

public readonly record struct CryArchiveEntry(string Name, short Variant, int ExpandedLength, bool Compressed, ReadOnlyMemory<byte> Stored);

public static class CryArchive
{
    private const int START = 0, HEADER = 16, EXPANDED = 4, VARIANT = 12, TERMINATOR = 1;
    private const int MIN_ENTRY = HEADER + TERMINATOR;
    private static readonly byte[] SIGNATURE = "strm"u8.ToArray();

    public static IReadOnlyList<CryArchiveEntry> Read(ReadOnlyMemory<byte> data)
    {
        if (!data.Span.StartsWith(SIGNATURE))
            throw new InvalidDataException("Missing CryEngine stream signature.");

        var position = SIGNATURE.Length;
        var limit = (data.Length - position) / MIN_ENTRY + TERMINATOR;
        return Array.AsReadOnly(Enumerable.Range(START, limit).TakeWhile(_ => position < data.Length)
            .Select(_ => _Next(data, ref position)).ToArray());
    }

    public static IEnumerable<CryArchiveEntry> DefaultAssets(IEnumerable<CryArchiveEntry> entries) =>
        entries.GroupBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.FirstOrDefault(entry => entry.Variant < START, group.First()));

    public static CryArchiveEntry FindDefault(IEnumerable<CryArchiveEntry> entries, string name) =>
        DefaultAssets(entries.Where(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase))).Select(entry => (CryArchiveEntry?)entry).FirstOrDefault()
        ?? throw new FileNotFoundException($"No CryEngine asset named {name}.", name);

    private static CryArchiveEntry _Next(ReadOnlyMemory<byte> data, ref int position)
    {
        var header = data.Span[position..];
        if (header.Length < MIN_ENTRY)
            throw new InvalidDataException("Truncated CryEngine stream entry header.");

        var packed = BinaryPrimitives.ReadInt32BigEndian(header);
        var expanded = BinaryPrimitives.ReadInt32BigEndian(header[EXPANDED..]);
        var variant = unchecked((short)BinaryPrimitives.ReadInt32BigEndian(header[VARIANT..]));
        var end = header[HEADER..].IndexOf(byte.MinValue);
        if (packed < START || expanded < START || end <= START)
            throw new InvalidDataException("Invalid CryEngine stream entry name or length.");

        position += HEADER + end + TERMINATOR;
        var compressed = packed > START;
        var length = compressed ? packed : expanded;
        if (length > data.Length - position)
            throw new InvalidDataException("CryEngine stream payload exceeds the archive.");

        var name = Encoding.UTF8.GetString(header.Slice(HEADER, end));
        var payload = data.Slice(position, length);
        position += length;
        return new(name, variant, expanded, compressed, payload);
    }
}
