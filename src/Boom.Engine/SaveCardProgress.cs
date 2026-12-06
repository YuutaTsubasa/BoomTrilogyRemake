using System.Text.Json;
using System.Text.Json.Nodes;

namespace Boom.Remake.Engine;

public readonly record struct SaveCardProgress(string? Level, int? Percent, bool ShowLocation)
{
    private readonly record struct Tokens(bool RingToken, bool TimeToken);
    private readonly record struct Stage(string[]? Treasures);
    private readonly record struct Item(string Level, string Name, string? Kind);
    private sealed class Journal
    {
        public string? Current { get; init; }
        public string[]? Cleared { get; init; }
        public string[]? CollectionBadges { get; init; }
        public Dictionary<string, string[]>? Treasures { get; init; }
        public Dictionary<string, Stage>? Stages { get; init; }
        public Dictionary<string, Tokens>? AdventureRecords { get; init; }
        public JsonObject? CrystalCounts { get; init; }
        public JsonObject? FireIceCounts { get; init; }
        public string[]? TradingCards { get; init; }
        public Dictionary<string, FireIceStageResult?>? FireIceRecords { get; init; }
        public string[]? FireIceMechs { get; init; }
        public CrystalToyWallet? ToyWallet { get; init; }
    }

    private const string CRYSTAL = "crystal", FIRE_ICE = "fire-ice", BLUEPRINT = "INST_BlueprintBox", SHARD = "INST_CrystalShardBox";
    private const string ZONE = "/Zone", FIRST_ZONE = "/ZoneA";
    private const int FIRST = 0, INITIAL_HAMMERS = 10, COMPLETE = 100;
    private const string STORED_PERCENT = "Percent";
    private const string BLUEPRINT_PREFAB = "BlueprintBoxA", SHARD_PREFAB = "CrystalShardBoxA", HAMMER = "HammerItemPod", JUNK = "JunkItemPod", PAINTING = "PaintingItemPod";
    private const string PERCENT = "%", RANGE = "–", DETAIL_GAP = "  ";
    public int? MaximumPercent { get; private init; }

    public string? Label => Percent is {} value
        ? _Percent(value)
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

    private string _Percent(int value)
    {
        if (MaximumPercent is {} high && high != value)
            return value + RANGE + high + PERCENT;

        return ShowLocation && !string.IsNullOrWhiteSpace(Level) ? value + PERCENT + DETAIL_GAP + Level : value + PERCENT;
    }

    private static SaveCardProgress _Progress(string game, Journal journal, Func<string, string, string?>? lookup, Func<string, FireIceLevelGoals?>? goals)
    {
        if (game == CRYSTAL && journal.CrystalCounts is {} crystal)
            return new SaveCardProgress(journal.Current, _StoredOrCountedPercent(crystal, (CrystalCompletion counts) => counts.Percent), ShowLocation: false);

        if (game == FIRE_ICE && journal.FireIceCounts is {} fire)
            return new SaveCardProgress(journal.Current, _StoredOrCountedPercent(fire, (FireIceCompletion counts) => counts.Percent), ShowLocation: false);

        if (journal.Cleared is null || game is not (CRYSTAL or FIRE_ICE))
            return new SaveCardProgress(journal.Current, null, ShowLocation: false);

        var items = _Items(journal, lookup);
        var cleared = journal.Cleared.OfType<string>().ToHashSet(StringComparer.Ordinal);
        return game == FIRE_ICE
            ? _FireIce(journal, items, cleared, lookup != null, goals)
            : _Crystal(journal, items, cleared, lookup != null);
    }

    private static int? _StoredOrCountedPercent<T>(JsonObject counts, Func<T, int> percent) where T : struct
    {
        if (counts[STORED_PERCENT] is JsonValue stored)
            return stored.TryGetValue<int>(out var value) && value is >= FIRST and <= COMPLETE ? value : null;

        try
        {
            return percent(counts.Deserialize<T>());
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Invalid save completion counts.", error);
        }
    }

    private static Item[] _Items(Journal journal, Func<string, string, string?>? lookup)
    {
        var saved = journal.Treasures ?? [];
        var stages = journal.Stages ?? [];
        return saved.Keys.Union(stages.Keys).SelectMany(level => (saved.GetValueOrDefault(level) ?? [])
            .Union(stages.GetValueOrDefault(level).Treasures ?? []).OfType<string>()
            .Select(name => new Item(level, name, lookup?.Invoke(level, name)))).ToArray();
    }

    private static SaveCardProgress _FireIce(Journal journal, Item[] items, HashSet<string> cleared, bool indexed, Func<string, FireIceLevelGoals?>? goals)
    {
        var finishes = (journal.FireIceRecords ?? []).Where(pair => pair.Value.HasValue)
            .ToDictionary(pair => pair.Key, pair => pair.Value.GetValueOrDefault(), StringComparer.Ordinal);
        cleared.UnionWith(finishes.Keys);
        if (!indexed && (cleared.Count != FIRST || items.Length != FIRST || journal.TradingCards is { Length: > FIRST }))
            return new SaveCardProgress(journal.Current, null, ShowLocation: false);

        var paintings = items.Where(item => item.Kind == PAINTING).Select(item => (item.Level, item.Name))
            .Union(finishes.SelectMany(pair => (pair.Value.PaintingPods ?? []).OfType<string>().Select(name => (Level: pair.Key, Name: name)))).ToArray();
        var cards = (journal.TradingCards ?? []).OfType<string>().Except(paintings.Select(item => item.Level)).ToArray();
        var collected = new FireIceCompletion(paintings.Length + cards.Length, cleared.Count, FIRST,
            INITIAL_HAMMERS + items.Count(item => item.Kind == HAMMER), items.Count(item => item.Kind == JUNK),
            journal.FireIceMechs?.OfType<string>().Distinct().Count() ?? FIRST);
        if (journal.FireIceMechs != null && goals != null && journal.FireIceRecords != null && cleared.SetEquals(finishes.Keys)
            && FireIcePerfectCredit.Count(finishes, goals, items.Select(i => (i.Level, i.Kind)), paintings.Select(i => i.Level).Concat(cards)) is {} perfect)
            return new SaveCardProgress(journal.Current, (collected with { PerfectLevels = perfect }).Percent, ShowLocation: false);

        var high = (collected with { PerfectLevels = cleared.Count }).Percent;
        return new SaveCardProgress(journal.Current, collected.Percent, ShowLocation: false) with { MaximumPercent = high == collected.Percent ? null : high };
    }

    private static SaveCardProgress _Crystal(Journal journal, Item[] items, HashSet<string> cleared, bool indexed)
    {
        var records = journal.AdventureRecords?.Values ?? Enumerable.Empty<Tokens>();
        var tokens = records.Count(record => record.RingToken) + records.Count(record => record.TimeToken);
        var badges = cleared.Select(_Entry).Distinct().Count() + (journal.CollectionBadges?.Distinct().Count() ?? FIRST);
        var counted = new CrystalCompletion(Count(BLUEPRINT, BLUEPRINT_PREFAB), Count(SHARD, SHARD_PREFAB), tokens, badges,
            journal.ToyWallet?.CompletionCount ?? FIRST);
        return new SaveCardProgress(journal.Current, counted.Percent, ShowLocation: false);

        int Count(string prefix, string prefab) => items.Count(item => indexed ? item.Kind == prefab : item.Name.StartsWith(prefix, StringComparison.Ordinal));
    }

    private static string _Entry(string path)
    {
        var at = path.IndexOf(ZONE, StringComparison.OrdinalIgnoreCase);
        return at < FIRST ? path : path[..at] + FIRST_ZONE;
    }
}
