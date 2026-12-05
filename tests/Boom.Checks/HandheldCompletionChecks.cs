using System.Text.Json;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldCompletionChecks
{
    [TestMethod]
    [DataRow(0, 0, 0, 0, 0, 0)]
    [DataRow(3, 0, 0, 1, 0, 2)]
    [DataRow(0, 0, 36, 0, 0, 15)]
    [DataRow(0, 0, 0, 34, 0, 45)]
    [DataRow(0, 0, 0, 0, 61, 9)]
    [DataRow(96, 0, 0, 0, 0, 15)]
    [DataRow(48, 40, 36, 34, 61, 100)]
    public void CrystalUsesSeparateCollectionsTokensBadgesAndToys(int blueprints, int crystals, int tokens, int badges, int toys, int expected) =>
        Assert.AreEqual(expected, new CrystalCompletion(blueprints, crystals, tokens, badges, toys).Percent);

    [TestMethod]
    public void ReadsTheEarlierToyCountFieldAndWritesItsIdentifiedName()
    {
        const string LEGACY = """{"SequenceSteps":61}""", TOYS = "Toys", OLD = "SequenceSteps";
        const int ALL = 61;
        var counts = JsonSerializer.Deserialize<CrystalCompletion>(LEGACY);
        Assert.AreEqual(ALL, counts.Toys);
        var encoded = JsonSerializer.SerializeToElement(counts);
        Assert.AreEqual(ALL, encoded.GetProperty(TOYS).GetInt32());
        Assert.IsFalse(encoded.TryGetProperty(OLD, out _));
    }

    [TestMethod]
    [DataRow(0, 0, 0, 0, 0, 0, 0)]
    [DataRow(0, 0, 0, 10, 0, 0, 1)]
    [DataRow(0, 1, 0, 11, 0, 0, 1)]
    [DataRow(36, 0, 0, 0, 0, 0, 19)]
    [DataRow(36, 74, 74, 70, 60, 11, 100)]
    public void FireIceUsesItsOwnCollectionsAndPerfectLevels(int paintings, int levels, int perfect, int hammers, int junk, int mechs, int expected) =>
        Assert.AreEqual(expected, new FireIceCompletion(paintings, levels, perfect, hammers, junk, mechs).Percent);
}
