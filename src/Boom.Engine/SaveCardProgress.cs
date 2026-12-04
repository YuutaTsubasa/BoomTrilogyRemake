namespace Boom.Remake.Engine;

public sealed record SaveCardProgress(int? Percent, string? Level)
{
    private sealed record Tokens(bool RingToken, bool TimeToken);
    private sealed record Stage(string[]? Treasures);
    private sealed record Journal(string? Current, string[]? Cleared, string[]? CollectionBadges,
        Dictionary<string, string[]>? Treasures, Dictionary<string, Stage>? Stages, Dictionary<string, Tokens>? AdventureRecords,
        CrystalCompletion? CrystalCounts, FireIceCompletion? FireIceCounts);
    private const string CRYSTAL = "crystal", FIRE_ICE = "fire-ice", BLUEPRINT = "INST_BlueprintBox", SHARD = "INST_CrystalShardBox";
    private const string ZONE = "/Zone", FIRST_ZONE = "/ZoneA";
    private const int FIRST = 0, INITIAL_HAMMERS = 10;

    public static SaveCardProgress? Read(SaveSlotFiles slot)
    {
        try
        {
            var journal = new SaveFile<Journal>(slot.Path).Read();
            if (journal is null)
                return null;

            return new(_Percent(slot.GameKey, journal), journal.Current);
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static int? _Percent(string game, Journal journal)
    {
        if (game == CRYSTAL && journal.CrystalCounts is {} crystal)
            return crystal.Percent;

        if (game == FIRE_ICE && journal.FireIceCounts is {} fire)
            return fire.Percent;

        if (journal.Cleared is null)
            return null;

        var saved = journal.Treasures ?? [];
        var stages = journal.Stages ?? [];
        var items = saved.Keys.Union(stages.Keys).SelectMany(level =>
            (saved.GetValueOrDefault(level) ?? []).Union(stages.GetValueOrDefault(level)?.Treasures ?? [])).ToArray();
        if (game == FIRE_ICE && journal.Cleared.Length == FIRST && items.Length == FIRST)
            return new FireIceCompletion(FIRST, FIRST, FIRST, INITIAL_HAMMERS, FIRST, FIRST).Percent;

        if (game != CRYSTAL)
            return null;

        var records = journal.AdventureRecords?.Values ?? Enumerable.Empty<Tokens>();
        var tokens = records.Count(record => record is { RingToken: true }) + records.Count(record => record is { TimeToken: true });
        var badges = journal.Cleared.Where(name => name != null).Select(_Entry).Distinct().Count() + (journal.CollectionBadges?.Distinct().Count() ?? FIRST);
        return new CrystalCompletion(Count(BLUEPRINT), Count(SHARD), tokens, badges, FIRST).Percent;

        int Count(string prefix) => items.Count(item => item?.StartsWith(prefix, StringComparison.Ordinal) == true);
    }

    private static string _Entry(string path)
    {
        var at = path.IndexOf(ZONE, StringComparison.OrdinalIgnoreCase);
        return at < FIRST ? path : path[..at] + FIRST_ZONE;
    }
}
