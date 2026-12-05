using System.Buffers.Binary;
using System.Text;

namespace Boom.Remake.Assets.WiiU;

public static class LyricLocationNames
{
    internal const string ENTRY = "../localization/converted/en/strings.bcsv";
    private const int HEADER = 16, WORD = sizeof(uint), UNIT = sizeof(char), COLUMNS = 2, FIRST = 0, NEXT = 1;
    private const uint HUB_01 = 0x26333e9a, HUB_02 = 0xbf3a6f20, HUB_02B = 0x4a6ff55e, BOAT = 0xc1f456af, SUB = 0xaee1164a;
    private const uint LEVEL_01 = 0xaaef8440, LEVEL_02 = 0x33e6d5fa, LEVEL_03 = 0x44e1e56c, LEVEL_04 = 0xda8570cf, LEVEL_05 = 0xad824059;
    private const uint LEVEL_06 = 0x348b11e3, LEVEL_07 = 0x438c2175, LEVEL_09 = 0xa4340c72, LEVEL_10 = 0xc4f38597;
    private static readonly UnicodeEncoding UTF16 = new(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true);
    private static readonly Dictionary<uint, string[]> LEVELS = new()
    {
        [LEVEL_01] = ["level01_lyricstomb"], [HUB_01] = ["hub01_excavationsite"],
        [LEVEL_02] = ["level02_ancientfactorypresent_a", "road_h1-r2"], [LEVEL_03] = ["level03_ancientfactorypast"],
        [BOAT] = ["vehicle_h1-bo"], [LEVEL_04] = ["level04_lyricsdigsite", "road_h1-r4", "e3_level04", "e3_road"],
        [HUB_02] = ["hub02_seasidevillage"], [HUB_02B] = ["hub02b_craterlake"],
        [LEVEL_05] = ["level05_sunkenruins", "road_h2-r5"], [LEVEL_06] = ["level06_oceanwaterfall", "e3_level06"],
        [SUB] = ["vehicle_06-su"], [LEVEL_07] = ["level07_mysteryisland", "road_h2-r7", "e3_level07_eggman"],
        [LEVEL_09] = ["level09_cloudcity"], [LEVEL_10] = ["level10_lyricslair"]
    };

    private static string _Name(ReadOnlyMemory<byte> table, int pool, uint start, uint end, uint units)
    {
        if (end > units || start >= end || BinaryPrimitives.ReadUInt16BigEndian(table.Span[(pool + (int)end * UNIT - UNIT)..]) != FIRST)
            throw new InvalidDataException("Invalid Wii U location name span.");

        try { return UTF16.GetString(table.Span.Slice(pool + (int)start * UNIT, (int)(end - start - NEXT) * UNIT)); }
        catch (DecoderFallbackException error) { throw new InvalidDataException("Invalid UTF-16 in a Wii U location name.", error); }
    }

    public static Dictionary<string, string> Read(ReadOnlyMemory<byte> table)
    {
        if (table.Length < HEADER || table.Length % UNIT != FIRST)
            throw new InvalidDataException("Truncated Wii U localized string table.");

        var count = Word(FIRST);
        if (count > (table.Length - HEADER) / (COLUMNS * WORD))
            throw new InvalidDataException("Truncated Wii U localized string directory.");

        var offsets = HEADER + (int)count * WORD;
        var pool = offsets + (int)count * WORD;
        var units = (table.Length - pool) / UNIT;
        var output = new Dictionary<string, string>();
        Array.ForEach(Enumerable.Range(FIRST, (int)count).ToArray(), i =>
        {
            var id = Word(HEADER + i * WORD);
            if (!LEVELS.TryGetValue(id, out var levels))
                return;

            var end = i + NEXT < count ? Word(offsets + (i + NEXT) * WORD) : (uint)units;
            var text = _Name(table, pool, Word(offsets + i * WORD), end, (uint)units);
            if (string.IsNullOrWhiteSpace(text) || text.Contains(char.MinValue) || levels.Any(level => !output.TryAdd(level, text)))
                throw new InvalidDataException("Duplicate or empty Wii U location name.");
        });
        if (output.Count != LEVELS.Values.Sum(levels => levels.Length))
            throw new InvalidDataException("Missing Wii U campaign location names.");

        return output;

        uint Word(int at) => BinaryPrimitives.ReadUInt32BigEndian(table.Span[at..]);
    }
}
