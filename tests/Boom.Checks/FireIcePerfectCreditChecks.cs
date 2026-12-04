using System.Text.Json;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class FireIcePerfectCreditChecks
{
    private const string MAIN = "Stage/ZoneA", SECOND = "Stage/ZoneB", MATERIAL = "HammerItemPod", JUNK = "JunkItemPod";
    private const string PAINTING = "PaintingItemPod", BONUS = "Thunder09/ZoneA", HOVER = "Hovercraft04/ZoneA";
    private const uint NONE = 0, ONE = 1, THREE = 3;

    [TestMethod]
    public void BuildsMainPartnerChallengeAndVehicleRequirementsFromTheirStageData()
    {
        (uint, float)? Goal(string key) => key is MAIN or SECOND or BONUS or HOVER ? (NONE, NONE) : null;
        Assert.AreEqual(new FireIceLevelGoals(NONE, THREE, THREE, NONE, NONE, PairedZone: SECOND),
            FireIcePerfectCredit.Goal(MAIN, Goal, [MATERIAL, JUNK, MATERIAL, JUNK, MATERIAL, JUNK]));
        Assert.AreEqual(new FireIceLevelGoals(ONE, NONE, NONE, NONE, NONE), FireIcePerfectCredit.Goal(SECOND, Goal, [PAINTING]));
        Assert.AreEqual(new FireIceLevelGoals(ONE, NONE, NONE, NONE, NONE), FireIcePerfectCredit.Goal(HOVER, Goal, []));
        Assert.IsTrue(FireIcePerfectCredit.Goal(BONUS, Goal, [])?.CompletionOnly);
        Assert.IsNull(FireIcePerfectCredit.Goal(SECOND, Goal, []));
        Assert.IsNull(FireIcePerfectCredit.Goal(MAIN, Goal, []));
        Assert.IsFalse(FireIcePerfectCredit.CompleteTable([MAIN, SECOND]));
    }

    [TestMethod]
    public void TrackedFinishesResolveTheLegacyRangeAndCountOnlySavedMechs()
    {
        const string GAME = "fire-ice", BOT = "bot", STAGE = "Stage", ZONE = "/ZoneA";
        const int WON = 5, HAMMERS = 10;
        var cleared = Enumerable.Range((int)ONE, (int)THREE).Select(i => STAGE + i + ZONE).Concat([MAIN, SECOND]).ToArray();
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var slot = new SaveSlotFiles(directory.FullName, GAME, (int)NONE);
            var finishes = cleared.ToDictionary(level => level, _ => FireIceStageResult.Finish(null, (int)NONE, ONE, null));
            using var data = JsonSerializer.SerializeToDocument(new { Cleared = cleared, FireIceRecords = finishes, FireIceMechs = new[] { BOT, BOT } });
            new SaveFile<JsonDocument>(slot.Path).Write(data);
            var index = new Dictionary<string, Dictionary<string, string>>();
            var expected = new FireIceCompletion((int)NONE, WON, WON, HAMMERS, (int)NONE, (int)ONE);
            var tracked = SaveCardProgress.Read(slot, index, _ => new(NONE, NONE, NONE, NONE, NONE));
            Assert.AreEqual(expected.Percent, tracked?.Percent);
            Assert.IsNull(tracked?.MaximumPercent);
            Assert.IsNotNull(SaveCardProgress.Read(slot, index, _ => null)?.MaximumPercent);
        }
        finally { directory.Delete(recursive: true); }
    }
}
