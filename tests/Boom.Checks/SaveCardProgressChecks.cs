using System.Text.Json;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class SaveCardProgressChecks
{
    private const string CRYSTAL = "crystal", FIRE_ICE = "fire-ice", LYRIC = "lyric", LEVEL = "Coast/Beach01";
    private const int FIRST = 0;
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void Cleanup() => _directory.Delete(recursive: true);

    [TestMethod]
    public void LegacyCrystalReadsTreasureAndStageJournalsWithoutDoubleCounting()
    {
        const string CRATES = """
            {"Current":"Coast/Beach01","Cleared":["Coast/Beach01"],"CollectionBadges":[],
             "Treasures":{"Coast/Beach01":["INST_BlueprintBoxA1","INST_BlueprintBoxA3"]},
             "Stages":{"Coast/Beach01":{"Treasures":["INST_BlueprintBoxA1","INST_BlueprintBoxA6"]}}}
            """;
        const int EXPECTED = 2;
        Assert.AreEqual(new SaveCardProgress(LEVEL, EXPECTED, ShowLocation: false), _Read(CRYSTAL, CRATES));
    }

    [TestMethod]
    public void CountsRepeatedAcrossSeparateStagesApplyIndependently()
    {
        const string STAGES = """
            {"Cleared":[],"Treasures":{"A":["INST_CrystalShardBoxA"],"B":["INST_CrystalShardBoxA"],"C":["INST_CrystalShardBoxA"]},
             "AdventureRecords":{"A":{"RingToken":true,"TimeToken":true}}}
            """;
        const int SHARDS = 3, TOKENS = 2;
        var expected = new CrystalCompletion(FIRST, SHARDS, TOKENS, FIRST, FIRST);
        Assert.AreEqual(expected.Percent, _Read(CRYSTAL, STAGES)?.Percent);
    }

    [TestMethod]
    [DataRow(FIRE_ICE, """{"Cleared":[],"Treasures":{}}""", 1)]
    [DataRow(FIRE_ICE, """{"Cleared":["Kodiak01/ZoneA"],"FireIceCounts":{"Paintings":4,"Levels":3,"Hammers":11}}""", 4)]
    [DataRow(CRYSTAL, """{"CrystalCounts":{"Blueprints":48,"CrystalShards":40,"RingAndTimeTokens":36,"Badges":34,"SequenceSteps":61}}""", 100)]
    [DataRow(CRYSTAL, """{"Cleared":[],"ToyWallet":{"Tokens":12,"RegularToys":7,"SpecialToy":false}}""", 1)]
    [DataRow(CRYSTAL, """{"Cleared":[],"ToyWallet":{"Tokens":60,"RegularToys":0,"SpecialToy":false}}""", 0)]
    public void ReadsNewAndTypedHandheldSaves(string game, string json, int expected) => Assert.AreEqual(expected, _Read(game, json)?.Percent);

    [TestMethod]
    [DataRow(LYRIC)]
    [DataRow(FIRE_ICE)]
    public void OnlyReportsTheSavedLocationWhenTheGameLacksRequiredCounts(string game)
    {
        const string LOCATION = """{"Current":"Coast/Beach01","Cleared":["previous"]}""";
        Assert.AreEqual(new SaveCardProgress(LEVEL, null, ShowLocation: false), _Read(game, LOCATION));
    }

    [TestMethod]
    public void LegacyPodsGetTheirKindFromTheStageAndNamesAreDeduplicated()
    {
        const string STAGE = "Island/ZoneA", HAMMER = "HammerItemPod", JUNK = "JunkItemPod", ONE = "Pod01", TWO = "Pod02", EXPECTED = "2%";
        const string EXISTING = """
            {"Cleared":["Island/ZoneA"],"Treasures":{"Island/ZoneA":["Pod01","Pod02"]},"Stages":{"Island/ZoneA":{"Treasures":["Pod02"]}}}
            """;
        var slot = new SaveSlotFiles(_directory.FullName, FIRE_ICE, FIRST);
        using var state = JsonDocument.Parse(EXISTING);
        new SaveFile<JsonDocument>(slot.Path).Write(state);
        var index = new Dictionary<string, Dictionary<string, string>> { [STAGE] = new() { [ONE] = HAMMER, [TWO] = JUNK } };
        Assert.AreEqual(EXPECTED, SaveCardProgress.Read(slot, index)?.Label);
    }

    [TestMethod]
    public void MissingPerfectFlagsProduceARangeOnlyWhenTheyCanChangeTheDisplayedPercent()
    {
        const string CLEARED = """{"Cleared":["A","B","C","D","E"]}""", EXPECTED = "2–3%";
        var slot = new SaveSlotFiles(_directory.FullName, FIRE_ICE, FIRST);
        using var state = JsonDocument.Parse(CLEARED);
        new SaveFile<JsonDocument>(slot.Path).Write(state);
        Assert.AreEqual(EXPECTED, SaveCardProgress.Read(slot, new Dictionary<string, Dictionary<string, string>>())?.Label);
    }

    private SaveCardProgress? _Read(string game, string json)
    {
        var slot = new SaveSlotFiles(_directory.FullName, game, FIRST);
        new SaveFile<JsonDocument>(slot.Path).Write(JsonDocument.Parse(json));
        var original = File.ReadAllBytes(slot.Path);
        var summary = SaveCardProgress.Read(slot);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(slot.Path));
        return summary;
    }
}
