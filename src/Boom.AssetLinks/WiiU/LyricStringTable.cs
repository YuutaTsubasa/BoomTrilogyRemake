using System.Buffers.Binary;
using System.Text;
using System.Globalization;
using Boom.Remake.IO;

namespace Boom.Remake.Assets.WiiU;

public static class LyricStringTable
{
    internal const string ENTRY = LyricLocationNames.ENTRY;
    private const int HEADER = 16, WORD = sizeof(uint), UNIT = sizeof(char), COLUMNS = 2, FIRST = 0, NEXT = 1;
    private const string HEX = "x8";
    private static readonly UnicodeEncoding UTF16 = new(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true);

    public static SortedDictionary<string, string> Read(ReadOnlyMemory<byte> table)
    {
        if (table.Length < HEADER || table.Length % UNIT != FIRST)
            throw new InvalidDataException("Truncated Wii U localized string table.");

        var count = Word(FIRST);
        if (count > (table.Length - HEADER) / (COLUMNS * WORD))
            throw new InvalidDataException("Truncated Wii U localized string directory.");

        var offsets = HEADER + (int)count * WORD;
        var pool = offsets + (int)count * WORD;
        var units = (uint)((table.Length - pool) / UNIT);
        var output = new SortedDictionary<string, string>(StringComparer.Ordinal);
        Array.ForEach(Enumerable.Range(FIRST, (int)count).ToArray(), i =>
        {
            var (start, end) = (Word(offsets + i * WORD), i + NEXT < count ? Word(offsets + (i + NEXT) * WORD) : units);
            if (end > units || start >= end || BinaryPrimitives.ReadUInt16BigEndian(table.Span[(pool + (int)end * UNIT - UNIT)..]) != FIRST
                || !output.TryAdd(_Name(Word(HEADER + i * WORD)), _Text(table.Span.Slice(pool + (int)start * UNIT, (int)(end - start - NEXT) * UNIT))))
                throw new InvalidDataException("Invalid or repeated Wii U localized string.");
        });
        return output;

        uint Word(int at) => BinaryPrimitives.ReadUInt32BigEndian(table.Span[at..]);
    }

    public static string Id(string key) => _Name(BitHelper.Crc32(Encoding.UTF8.GetBytes(key)));

    private static string _Name(uint id) => id.ToString(HEX, CultureInfo.InvariantCulture);

    private static string _Text(ReadOnlySpan<byte> bytes)
    {
        try { return UTF16.GetString(bytes); }
        catch (DecoderFallbackException error) { throw new InvalidDataException("Invalid UTF-16 in a Wii U localized string.", error); }
    }
}
