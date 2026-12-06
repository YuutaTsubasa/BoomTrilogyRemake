using System.Text.Json;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LyricSaveCardChecks
{
    private const int FIRST = 1, OBJECTIVES = 48, SLOT = 0;
    private const string GAME = "lyric", LEVEL = "test-level", GOAL = "Objective";
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
    private static Dictionary<string, int> _Goals() => Enumerable.Range(FIRST, OBJECTIVES).ToDictionary(i => GOAL + i, i => i);

    [TestCleanup]
    public void Cleanup() => _directory.Delete(recursive: true);

    [TestMethod]
    public void UsesTheLastReachedObjectiveAndCountsEachCollectedObjectOnce()
    {
        const string ID = "Stage_Chest_01", V1 = "Stage_Chest_01_V1", V2 = "Other_Chest_02_V2", V3 = "Other_Chest_03_V3";
        const string CROWN = "Stage_Crown_01", SHINY = "Stage_Shiny_01", CHOICE = "CHOICE_UPGRADE_TEST";
        const int MID = 24, EARLY = 12, TIERS = 3, RINGS = 1000;
        var slot = _Write(new { Completion = new LyricSaveCounters(RINGS, TIERS),
            Stats = new[] { ID, V1, V2, V3, CROWN, SHINY, CHOICE, CROWN, GOAL + MID, GOAL + EARLY } });
        var original = File.ReadAllBytes(slot.Path);
        var result = LyricSaveCard.Read(slot, _Goals);
        var expected = new LyricCompletion(FIRST, FIRST, FIRST, RINGS, FIRST, TIERS, MID).Percent;
        Assert.AreEqual(new SaveCardProgress(LEVEL, expected, ShowLocation: false), result);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(slot.Path));
    }

    [TestMethod]
    public void MissingCountsAndIncompleteObjectiveTablesKeepTheLocation()
    {
        string[] stats = [];
        var fallback = new SaveCardProgress(LEVEL, null, ShowLocation: false);
        var requested = false;
        Assert.AreEqual(fallback, LyricSaveCard.Read(_Write(new { Stats = stats }), () => { requested = true; return _Goals(); }));
        Assert.IsFalse(requested);
        Assert.AreEqual(fallback, LyricSaveCard.Read(_Write(new { Stats = stats, Completion = new { Rings = FIRST } }), _Goals));
        var slot = _Write(new { Stats = stats, Completion = new LyricSaveCounters(FIRST, SLOT) });
        Assert.AreEqual(fallback, LyricSaveCard.Read(slot, () => null));
        var invalid = _Goals();
        invalid[GOAL + OBJECTIVES] = FIRST;
        Assert.AreEqual(fallback, LyricSaveCard.Read(slot, () => invalid));
        var result = LyricSaveCard.Read(slot, _Goals);
        Assert.IsNotNull(result);
        const string NONZERO = "1%  test-level";
        Assert.AreEqual(NONZERO, (result.Value with { ShowLocation = true }).Label);
    }

    [TestMethod]
    public void RingsAccumulateAcrossPickupsWithoutUnderflowOrWraparound()
    {
        const int TWO = 2;
        var counters = new LyricSaveCounters(uint.MaxValue - FIRST, SLOT);
        Assert.AreEqual(counters, counters.CollectRings(-FIRST));
        Assert.AreEqual(uint.MaxValue, counters.CollectRings(TWO).Rings);
        Assert.AreEqual((uint)TWO, new LyricSaveCounters(FIRST, SLOT).CollectRings(FIRST).Rings);
    }

    private SaveSlotFiles _Write(object state)
    {
        var slot = new SaveSlotFiles(_directory.FullName, GAME, SLOT);
        using var payload = JsonSerializer.SerializeToDocument(new { Current = LEVEL, State = state });
        new SaveFile<JsonDocument>(slot.Path).Write(payload);
        return slot;
    }
}
