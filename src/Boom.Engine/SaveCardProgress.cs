namespace Boom.Remake.Engine;

public sealed record SaveCardProgress(int? Percent, string? Level)
{
    private sealed record Tokens(bool RingToken, bool TimeToken);
    private sealed record Stage(string[]? Treasures);
    private sealed record Journal(string? Current, string[]? Cleared, string[]? CollectionBadges,
        Dictionary<string, string[]>? Treasures, Dictionary<string, Stage>? Stages, Dictionary<string, Tokens>? AdventureRecords,
        CrystalCompletion? CrystalCounts, FireIceCompletion? FireIceCounts, string[]? TradingCards, Dictionary<string, FireIceStageResult>? FireIceRecords,
        string[]? FireIceMechs, CrystalToyWallet? ToyWallet);
    private const string CRYSTAL = "crystal", FIRE_ICE = "fire-ice", BLUEPRINT = "INST_BlueprintBox", SHARD = "INST_CrystalShardBox";
    private const string ZONE = "/Zone", FIRST_ZONE = "/ZoneA";
    private const int FIRST = 0, INITIAL_HAMMERS = 10;
    private const string BLUEPRINT_PREFAB = "BlueprintBoxA", SHARD_PREFAB = "CrystalShardBoxA", HAMMER = "HammerItemPod", JUNK = "JunkItemPod", PAINTING = "PaintingItemPod";
    private const string PERCENT = "%", RANGE = "–", DETAIL_GAP = "  ";
    public int? MaximumPercent { get; private init; }
    public bool ShowLocation { get; init; }
    public string? Label => Percent is {} value
        ? MaximumPercent is {} high && high != value ? value + RANGE + high + PERCENT
            : ShowLocation && !string.IsNullOrWhiteSpace(Level) ? value + PERCENT + DETAIL_GAP + Level : value + PERCENT
        : Level;

    public static SaveCardProgress? Read(SaveSlotFiles slot) => Read(slot, null);

    public static SaveCardProgress? Read(SaveSlotFiles slot, IReadOnlyDictionary<string, Dictionary<string, string>>? index,
        Func<string, FireIceLevelGoals?>? goals = null) =>
        ReadWithLookup(slot, index == null ? null : (level, name) => index.GetValueOrDefault(level)?.GetValueOrDefault(name), goals);

    internal static SaveCardProgress? ReadWithLookup(SaveSlotFiles slot, Func<string, string, string?>? lookup, Func<string, FireIceLevelGoals?>? goals = null)
    {
        try
        {
            var journal = new SaveFile<Journal>(slot.Path).Read();
            if (journal is null)
                return null;

            return _Progress(slot.GameKey, journal, lookup, goals);
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static SaveCardProgress _Progress(string game, Journal journal, Func<string, string, string?>? lookup, Func<string, FireIceLevelGoals?>? goals)
    {
        if (game == CRYSTAL && journal.CrystalCounts is {} crystal)
            return new(crystal.Percent, journal.Current);

        if (game == FIRE_ICE && journal.FireIceCounts is {} fire)
            return new(fire.Percent, journal.Current);

        if (journal.Cleared is null || game is not (CRYSTAL or FIRE_ICE))
            return new(null, journal.Current);

        var saved = journal.Treasures ?? [];
        var stages = journal.Stages ?? [];
        var items = saved.Keys.Union(stages.Keys).SelectMany(level => (saved.GetValueOrDefault(level) ?? [])
            .Union(stages.GetValueOrDefault(level)?.Treasures ?? []).OfType<string>()
            .Select(name => (Level: level, Name: name, Kind: lookup?.Invoke(level, name)))).ToArray();
        var cleared = journal.Cleared.OfType<string>().ToHashSet(StringComparer.Ordinal);
        if (game == FIRE_ICE)
        {
            var finishes = (journal.FireIceRecords ?? []).Where(pair => pair.Value != null).ToArray();
            cleared.UnionWith(finishes.Select(pair => pair.Key));
            if (lookup == null && (cleared.Count != FIRST || items.Length != FIRST || journal.TradingCards is { Length: > FIRST }))
                return new(null, journal.Current);

            var paintings = items.Where(item => item.Kind == PAINTING).Select(item => (item.Level, item.Name))
                .Union(finishes.SelectMany(pair => (pair.Value.PaintingPods ?? []).OfType<string>().Select(name => (Level: pair.Key, Name: name)))).ToArray();
            var cards = (journal.TradingCards ?? []).OfType<string>().Except(paintings.Select(item => item.Level)).ToArray();
            var collected = new FireIceCompletion(paintings.Length + cards.Length, cleared.Count, FIRST,
                INITIAL_HAMMERS + items.Count(item => item.Kind == HAMMER), items.Count(item => item.Kind == JUNK),
                journal.FireIceMechs?.OfType<string>().Distinct().Count() ?? FIRST);
            if (journal.FireIceMechs != null && goals != null && journal.FireIceRecords is {} tracked && cleared.SetEquals(tracked.Keys)
                && FireIcePerfectCredit.Count(tracked, goals, items.Select(i => (i.Level, i.Kind)), paintings.Select(i => i.Level).Concat(cards)) is {} perfect)
                return new((collected with { PerfectLevels = perfect }).Percent, journal.Current);

            var high = (collected with { PerfectLevels = cleared.Count }).Percent;
            return new(collected.Percent, journal.Current) { MaximumPercent = high == collected.Percent ? null : high };
        }

        var records = journal.AdventureRecords?.Values ?? Enumerable.Empty<Tokens>();
        var tokens = records.Count(record => record is { RingToken: true }) + records.Count(record => record is { TimeToken: true });
        var badges = cleared.Select(_Entry).Distinct().Count() + (journal.CollectionBadges?.Distinct().Count() ?? FIRST);
        var counted = new CrystalCompletion(Count(BLUEPRINT, BLUEPRINT_PREFAB), Count(SHARD, SHARD_PREFAB), tokens, badges,
            journal.ToyWallet?.CompletionCount ?? FIRST);
        return new(counted.Percent, journal.Current);

        int Count(string prefix, string prefab) => items.Count(item => lookup == null ? item.Name.StartsWith(prefix, StringComparison.Ordinal) : item.Kind == prefab);
    }

    private static string _Entry(string path)
    {
        var at = path.IndexOf(ZONE, StringComparison.OrdinalIgnoreCase);
        return at < FIRST ? path : path[..at] + FIRST_ZONE;
    }
}
