using System.Globalization;

namespace Boom.Remake.Assets.WiiU;

public static class LyricObjectiveIndex
{
    internal const string ENTRY = "scripts/brb_definitions/brbuserstats.lua";
    private const string PREFIX = "CritObj_", UNIQUE = "2", CRITICAL = "5", GLOBAL = "1", ALPHA = "17", BETA = "18", SET = "3", LINK = "0";
    private const char SEPARATOR = ' ';
    private const int EMPTY = 0, FIRST = 1, BANK = 24, OBJECTIVES = BANK * 2;

    public static Dictionary<string, int> Read(ReadOnlyMemory<byte> script)
    {
        var stats = LyricStatTables.Unique(LuaConstantChunk.Read(script));
        var positions = stats.Where(pair => pair.Key.StartsWith(PREFIX, StringComparison.Ordinal))
            .ToDictionary(pair => pair.Key, pair => _Position(pair.Value));
        if (positions.Count != OBJECTIVES || positions.Values.Distinct().Count() != OBJECTIVES)
            throw new InvalidDataException("Incomplete or repeated Wii U critical objectives.");

        return positions;
    }

    private static int _Position(object value)
    {
        if (value is not string text || text.Split(SEPARATOR, StringSplitOptions.RemoveEmptyEntries)
            is not [UNIQUE, CRITICAL, GLOBAL, var bank, SET, LINK, var slot] || bank is not (ALPHA or BETA)
            || !int.TryParse(slot, NumberStyles.None, CultureInfo.InvariantCulture, out var position) || position is < FIRST or > BANK)
            throw new InvalidDataException("Invalid Wii U critical objective definition.");

        return position + (bank == BETA ? BANK : EMPTY);
    }
}
