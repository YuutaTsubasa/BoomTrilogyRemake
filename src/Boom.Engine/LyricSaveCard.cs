namespace Boom.Remake.Engine;

public sealed record LyricSaveCounters(uint Rings, uint TeamUpgradeLevels)
{
    private const int NONE = 0;
    public LyricSaveCounters CollectRings(int rings) => rings <= NONE ? this
        : this with { Rings = (uint)Math.Min(uint.MaxValue, (ulong)Rings + (uint)rings) };
}

public static class LyricSaveCard
{
    private sealed record Counts(uint? Rings, uint? TeamUpgradeLevels);
    private sealed record State(Counts? Completion, string[]? Stats);
    private sealed record Journal(string? Current, State? State);
    private const string CHEST = "_Chest_", SHINY = "_Shiny_", CROWN = "_Crown_", CHOICE = "CHOICE_UPGRADE_";
    private const string FIRST_VERSION = "_V1", SECOND_VERSION = "_V2", THIRD_VERSION = "_V3";
    private const int NONE = 0, FIRST = 1;

    public static SaveCardProgress? Read(SaveSlotFiles slot, Func<IReadOnlyDictionary<string, int>?> objectives)
    {
        try
        {
            var journal = new SaveFile<Journal>(slot.Path).Read();
            if (journal == null)
                return null;

            if (journal.State is not { Completion: { Rings: {} rings, TeamUpgradeLevels: {} upgrades }, Stats: {} saved } || objectives() is not {} goals
                || goals.Count != LyricCompletion.OBJECTIVES || !goals.Values.Order().SequenceEqual(Enumerable.Range(FIRST, LyricCompletion.OBJECTIVES)))
                return new(null, journal.Current);

            var stats = saved.OfType<string>().Distinct(StringComparer.Ordinal).ToArray();
            var chests = stats.Where(key => key.Contains(CHEST, StringComparison.Ordinal)
                && !key.EndsWith(SECOND_VERSION, StringComparison.Ordinal) && !key.EndsWith(THIRD_VERSION, StringComparison.Ordinal))
                .Select(key => key.EndsWith(FIRST_VERSION, StringComparison.Ordinal) ? key[..^FIRST_VERSION.Length] : key).Distinct().Count();
            var completion = new LyricCompletion((uint)chests, Count(SHINY), Count(CROWN), rings,
                (uint)stats.Count(key => key.StartsWith(CHOICE, StringComparison.Ordinal)), upgrades,
                (uint)stats.Select(key => goals.GetValueOrDefault(key)).DefaultIfEmpty(NONE).Max());
            return new(completion.Percent, journal.Current);

            uint Count(string marker) => (uint)stats.Count(key => key.Contains(marker, StringComparison.Ordinal));
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
