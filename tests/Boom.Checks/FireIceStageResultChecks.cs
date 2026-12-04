using System.Text.Json;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class FireIceStageResultChecks
{
    private const string A = "Pod A", B = "Pod B";
    private const int ZERO = 0, RINGS = 12, BETTER_RINGS = 18, SLOW = 9000, FAST = 6000;

    [TestMethod]
    public void KeepsIndependentPersonalBestsAndDistinctPaintingsAcrossVisits()
    {
        var first = FireIceStageResult.Finish(null, RINGS, FAST, A);
        var second = FireIceStageResult.Finish(first, BETTER_RINGS, SLOW, B);
        var third = FireIceStageResult.Finish(second, ZERO, ZERO, A);
        Assert.AreEqual(BETTER_RINGS, third.MostRings);
        Assert.AreEqual((long)FAST, third.FastestTicks);
        Assert.IsTrue(third.PaintingPods.SetEquals([A, B]));
        Assert.IsTrue(first.PaintingPods.SetEquals([A]));
    }

    [TestMethod]
    public void ChallengeOnlyFlagsAndPersonalBestsReferToOneZone()
    {
        const string LEVEL = "Sub/ZoneB", GAME = "fire-ice";
        const int WON = 1, INITIAL_HAMMERS = 10;
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var slot = new SaveSlotFiles(dir.FullName, GAME, ZERO);
            var records = new Dictionary<string, FireIceStageResult> { [LEVEL] = FireIceStageResult.Finish(null, RINGS, FAST, null) };
            using var payload = JsonSerializer.SerializeToDocument(new { Cleared = new[] { LEVEL }, FireIceRecords = records });
            new SaveFile<JsonDocument>(slot.Path).Write(payload);
            var result = SaveCardProgress.Read(slot, new Dictionary<string, Dictionary<string, string>>());
            var expected = new FireIceCompletion(ZERO, WON, ZERO, INITIAL_HAMMERS, ZERO, ZERO);
            Assert.AreEqual(expected.Percent, result?.Percent);
            Assert.IsNull(result?.MaximumPercent);
        }
        finally { dir.Delete(recursive: true); }
    }

    [TestMethod]
    public void SeparatePodWinsAndTheirStageLegacyFlagAreCountedOnce()
    {
        const string GAME = "fire-ice", LEVEL = "Sub/ZoneA", TYPE = "PaintingItemPod";
        const string PAYLOAD = """
            {"Cleared":["Sub/ZoneA"],"TradingCards":["Sub/ZoneA"],"Treasures":{"Sub/ZoneA":["Pod A"]},
             "FireIceRecords":{"Sub/ZoneA":{"MostRings":12,"FastestTicks":6000,"PaintingPods":["Pod A","Pod B"]},
                 "Other/ZoneB":{"MostRings":1,"FastestTicks":100,"PaintingPods":[]}}}
            """;
        const int TOTAL = 2, WON = 2, INITIAL = 10;
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var slot = new SaveSlotFiles(dir.FullName, GAME, ZERO);
            using var payload = JsonDocument.Parse(PAYLOAD);
            new SaveFile<JsonDocument>(slot.Path).Write(payload);
            var index = new Dictionary<string, Dictionary<string, string>> { [LEVEL] = new() { [A] = TYPE, [B] = TYPE } };
            var expected = new FireIceCompletion(TOTAL, WON, ZERO, INITIAL, ZERO, ZERO);
            Assert.AreEqual(expected.Percent, SaveCardProgress.Read(slot, index)?.Percent);
        }
        finally { dir.Delete(recursive: true); }
    }
}
