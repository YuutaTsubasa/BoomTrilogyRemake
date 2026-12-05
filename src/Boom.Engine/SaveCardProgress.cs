using System.Text.Json.Nodes;

namespace Boom.Remake.Engine;

public readonly record struct SaveCardProgress(string? Level, int? Percent)
{
    private const string CURRENT = "Current", CRYSTAL = "crystal", FIRE_ICE = "fire-ice";
    private const string CRYSTAL_COUNTS = "CrystalCounts", FIRE_ICE_COUNTS = "FireIceCounts", PERCENT = "Percent";
    private const int EMPTY = 0, COMPLETE = 100;

    public static SaveCardProgress? Read(SaveSlotFiles slot)
    {
        try
        {
            var journal = new SaveFile<JsonObject>(slot.Path).Read();
            if (journal == null)
                return null;

            var counts = slot.GameKey switch { CRYSTAL => journal[CRYSTAL_COUNTS], FIRE_ICE => journal[FIRE_ICE_COUNTS], _ => null };
            var percent = counts is JsonObject fields && fields[PERCENT] is JsonValue number
                && number.TryGetValue<int>(out var value) && value is >= EMPTY and <= COMPLETE ? value : (int?)null;
            var level = journal[CURRENT] is JsonValue location && location.TryGetValue<string>(out var name) ? name : null;
            return new(level, percent);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }
}
