namespace Boom.Remake.Engine;

public readonly record struct FireIceLevelRecord(bool Completed, uint Paintings, uint Hammers, uint Junk, uint BestRings, float BestSeconds);

public readonly record struct FireIceLevelGoals(uint Paintings, uint Hammers, uint Junk, uint Rings, float Seconds,
    bool CompletionOnly = false, string? PairedZone = null)
{
    private const float ZERO = 0f, SECONDS_PER_MINUTE = 60f, MINUTES_PER_SECOND = 1f / SECONDS_PER_MINUTE;

    public bool Met(FireIceLevelRecord record)
    {
        if (!record.Completed || CompletionOnly)
            return record.Completed;

        return record.Paintings >= Paintings && record.Hammers >= Hammers && record.Junk >= Junk && record.BestRings >= Rings
            && (Seconds <= ZERO || record.BestSeconds > ZERO && _WholeSeconds(record.BestSeconds) <= Seconds);
    }

    public static int CountPerfect(IReadOnlyDictionary<string, FireIceLevelGoals> goals, IReadOnlyDictionary<string, FireIceLevelRecord> records)
    {
        var met = goals.Where(pair => records.TryGetValue(pair.Key, out var record) && pair.Value.Met(record))
            .Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);
        return met.Count(level => goals[level].PairedZone is not {} partner || met.Contains(partner));
    }

    private static float _WholeSeconds(float seconds)
    {
        var minutes = (uint)(seconds * MINUTES_PER_SECOND);
        var remainder = MathF.Max(ZERO, seconds - minutes * SECONDS_PER_MINUTE);
        return minutes * SECONDS_PER_MINUTE + (uint)remainder;
    }
}
