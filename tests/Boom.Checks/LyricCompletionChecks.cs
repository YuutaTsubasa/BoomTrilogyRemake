using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LyricCompletionChecks
{
    private const uint ZERO = 0, ONE = 1, CHESTS = 176, SHINIES = 68, CROWNS = 198, RINGS = 25000, CHOICES = 9, UPGRADES = 16, OBJECTIVES = 48;
    private const uint FIRST_BANK = 24, SOME_RINGS = 185, MIXED = 0x3c36a016, HALF_STORY = 0x3e4dd2f2, ALL_STORY = 0x3ecd4fdf, ALL_COLLECTIONS = 0x3f19db23;

    [TestMethod]
    public void ReproducesTheSavedFloatForObjectivesAndCollectionGroups()
    {
        Check(new(ONE, ZERO, ONE, SOME_RINGS, ZERO, ZERO, ONE), MIXED);
        Check(new(ZERO, ZERO, ZERO, ZERO, ZERO, ZERO, FIRST_BANK), HALF_STORY);
        Check(new(ZERO, ZERO, ZERO, ZERO, ZERO, ZERO, OBJECTIVES), ALL_STORY);
        Check(new(CHESTS, SHINIES, CROWNS, RINGS, CHOICES, UPGRADES, ZERO), ALL_COLLECTIONS);

        static void Check(LyricCompletion input, uint expected) =>
            Assert.AreEqual(expected, BitConverter.SingleToUInt32Bits(input.Fraction));
    }

    [TestMethod]
    public void EmptyStaysZeroAndCappedTotalsStayAtFullCompletion()
    {
        var full = new LyricCompletion(CHESTS, SHINIES, CROWNS, RINGS, CHOICES, UPGRADES, OBJECTIVES);
        Assert.AreEqual((float)ZERO, new LyricCompletion().Fraction);
        Assert.AreEqual((float)ONE, full.Fraction);
        Assert.AreEqual(full.Fraction, (full with { Rings = uint.MaxValue, ChoiceUpgrades = uint.MaxValue }).Fraction);
    }

    [TestMethod]
    public void FileCardsShowOnePercentForAnyNonzeroFractionBelowOnePercent()
    {
        var oneRing = new LyricCompletion(ZERO, ZERO, ZERO, ONE, ZERO, ZERO, ZERO);
        Assert.AreEqual((int)ZERO, new LyricCompletion().Percent);
        Assert.AreEqual((int)ONE, oneRing.Percent);
        Assert.AreEqual((int)ONE, (oneRing with { LastObjective = ONE }).Percent);
        const int FIRST_BANK_PERCENT = 20;
        Assert.AreEqual(FIRST_BANK_PERCENT, (oneRing with { LastObjective = FIRST_BANK }).Percent);
    }
}
