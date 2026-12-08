using System.Text.Json;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CrystalAdventureJournalChecks
{
    private const string CRYSTAL = "crystal", LEVEL = "example", STATE = "State", CLEARED = "Cleared", UNRELATED = "Unknown", RETAINED = "keep";
    private const string RECORDS = "AdventureRecords";
    private const int FIRST = 0, BEST_RINGS = 30, FEWER_RINGS = 4, TARGET_RINGS = 25;
    private const int TOKENS = 2, BADGES = 1;
    private const long SLOW = 1200, FAST = 300, TARGET_TICKS = 1000;
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void PreservesLegacyTokensAndMergesTheRecordsWithoutDuplicatingClears()
    {
        const string LEGACY = """{"Version":1,"Unknown":"keep","State":{"Cleared":[],"AdventureRecords":{"example":{"TimeToken":true,"Unknown":"keep"}},"Unknown":"keep"}}""";
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, FIRST);
        File.WriteAllText(slot.Path, LEGACY);

        var first = CrystalAdventureJournal.RecordClear(slot, LEVEL, BEST_RINGS, SLOW, TARGET_RINGS, TARGET_TICKS);
        Assert.AreEqual(new CrystalAdventureRecord(BEST_RINGS, SLOW, true, true), first);
        var next = CrystalAdventureJournal.RecordClear(slot, LEVEL, FEWER_RINGS, FAST, TARGET_RINGS, TARGET_TICKS);
        Assert.AreEqual(new CrystalAdventureRecord(BEST_RINGS, FAST, true, true), next);
        Assert.AreEqual(new CrystalCompletion(FIRST, FIRST, TOKENS, BADGES, FIRST).Percent, SaveCardProgress.Read(slot)?.Percent);

        using var journal = JsonDocument.Parse(File.ReadAllText(slot.Path));
        Assert.AreEqual(RETAINED, journal.RootElement.GetProperty(UNRELATED).GetString());
        var state = journal.RootElement.GetProperty(STATE);
        var cleared = state.GetProperty(CLEARED);
        Assert.AreEqual(BADGES, cleared.GetArrayLength());
        Assert.AreEqual(LEVEL, cleared[FIRST].GetString());
        Assert.AreEqual(RETAINED, state.GetProperty(UNRELATED).GetString());
        Assert.AreEqual(RETAINED, state.GetProperty(RECORDS).GetProperty(LEVEL).GetProperty(UNRELATED).GetString());
    }

    [TestMethod]
    public void UpdatesStoredCountsOncePerTokenAndStageBadge()
    {
        const string COUNTS = "CrystalCounts", ZONE_A = "example/ZoneA", ZONE_B = "example/ZoneB";
        const int BLUEPRINTS = 10;
        const string LEGACY = """
            {"Version":1,"State":{"Cleared":[],"CrystalCounts":{"Blueprints":10,"RingAndTimeTokens":0,"Badges":0,"Percent":3,"Unknown":"keep"}}}
            """;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, FIRST);
        File.WriteAllText(slot.Path, LEGACY);

        CrystalAdventureJournal.RecordClear(slot, ZONE_A, BEST_RINGS, FAST, TARGET_RINGS, TARGET_TICKS);
        CrystalAdventureJournal.RecordClear(slot, ZONE_A, BEST_RINGS, FAST, TARGET_RINGS, TARGET_TICKS);
        CrystalAdventureJournal.RecordClear(slot, ZONE_B, FEWER_RINGS, SLOW, TARGET_RINGS, TARGET_TICKS);

        var expected = new CrystalCompletion(BLUEPRINTS, FIRST, TOKENS, BADGES, FIRST);
        Assert.AreEqual(expected.Percent, SaveCardProgress.Read(slot)?.Percent);
        using var journal = JsonDocument.Parse(File.ReadAllText(slot.Path));
        var counts = journal.RootElement.GetProperty(STATE).GetProperty(COUNTS);
        Assert.AreEqual(BLUEPRINTS, counts.GetProperty(nameof(CrystalCompletion.Blueprints)).GetInt32());
        Assert.AreEqual(TOKENS, counts.GetProperty(nameof(CrystalCompletion.RingAndTimeTokens)).GetInt32());
        Assert.AreEqual(BADGES, counts.GetProperty(nameof(CrystalCompletion.Badges)).GetInt32());
        Assert.AreEqual(RETAINED, counts.GetProperty(UNRELATED).GetString());
    }

    [TestMethod]
    [DataRow("""{"Version":1,"State":{"CrystalCounts":{"Percent":50}}}""", 52)]
    [DataRow("""{"Version":1,"State":{"CrystalCounts":{"Percent":99}}}""", 100)]
    [DataRow("""{"Version":1,"State":{"CrystalCounts":{"Percent":100}}}""", 100)]
    public void RetainsStoredProgressWhenOlderSavesOnlyHaveAPercent(string legacy, int expectedPercent)
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, FIRST);
        File.WriteAllText(slot.Path, legacy);

        CrystalAdventureJournal.RecordClear(slot, LEVEL, BEST_RINGS, FAST, TARGET_RINGS, TARGET_TICKS);
        CrystalAdventureJournal.RecordClear(slot, LEVEL, BEST_RINGS, FAST, TARGET_RINGS, TARGET_TICKS);

        Assert.AreEqual(expectedPercent, SaveCardProgress.Read(slot)?.Percent);
    }

    [TestMethod]
    public void SimultaneousClearsKeepBothPersonalBests()
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, FIRST);
        Parallel.Invoke(
            () => CrystalAdventureJournal.RecordClear(slot, LEVEL, BEST_RINGS, SLOW, TARGET_RINGS, TARGET_TICKS),
            () => CrystalAdventureJournal.RecordClear(slot, LEVEL, FEWER_RINGS, FAST, TARGET_RINGS, TARGET_TICKS));
        var record = CrystalAdventureJournal.RecordClear(slot, LEVEL, FEWER_RINGS, SLOW, TARGET_RINGS, TARGET_TICKS);
        Assert.AreEqual(new CrystalAdventureRecord(BEST_RINGS, FAST, true, true), record);
    }
}
