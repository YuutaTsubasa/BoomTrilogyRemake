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
    public void CrystalUsesSeparateCollectionsTokensBadgesAndSequence(int blueprints, int crystals, int tokens, int badges, int steps, int expected) =>
        Assert.AreEqual(expected, new CrystalCompletion(blueprints, crystals, tokens, badges, steps).Percent);

    [TestMethod]
    [DataRow(0, 0, 0, 0, 0, 0, 0)]
    [DataRow(0, 0, 0, 10, 0, 0, 1)]
    [DataRow(0, 1, 0, 11, 0, 0, 1)]
    [DataRow(36, 0, 0, 0, 0, 0, 19)]
    [DataRow(36, 74, 74, 70, 60, 11, 100)]
    public void FireIceUsesItsOwnCollectionsAndPerfectLevels(int paintings, int levels, int perfect, int hammers, int junk, int mechs, int expected) =>
        Assert.AreEqual(expected, new FireIceCompletion(paintings, levels, perfect, hammers, junk, mechs).Percent);
}
