using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class FireIceLevelGoalChecks
{
    private const uint NONE = 0, ONE = 1, THREE = 3, RINGS = 40;
    private const float TARGET = 90f, ON_TIME = 90.99f, LATE = 91f;
    private static readonly FireIceLevelGoals GOALS = new(ONE, THREE, THREE, RINGS, TARGET);
    private static readonly FireIceLevelRecord MET = new(true, ONE, THREE, THREE, RINGS, ON_TIME);

    [TestMethod]
    public void BestRingsCollectiblesAndWholeSecondsMustEachMeetTheirGoal()
    {
        Assert.IsTrue(GOALS.Met(MET));
        Assert.IsFalse(GOALS.Met(MET with { Completed = false }));
        Assert.IsFalse(GOALS.Met(MET with { Paintings = NONE }));
        Assert.IsFalse(GOALS.Met(MET with { Hammers = NONE }));
        Assert.IsFalse(GOALS.Met(MET with { Junk = NONE }));
        Assert.IsFalse(GOALS.Met(MET with { BestRings = RINGS - ONE }));
        Assert.IsFalse(GOALS.Met(MET with { BestSeconds = LATE }));
        Assert.IsFalse(GOALS.Met(MET with { BestSeconds = NONE }));
        Assert.IsTrue((GOALS with { Seconds = NONE }).Met(MET with { BestSeconds = NONE }));
    }

    [TestMethod]
    public void TheMainZoneDependsOnItsCompanionAndEachCanEarnCredit()
    {
        const string A = "Main", B = "Challenge", RACE = "Bonus";
        const int BONUS_ONLY = 1, ALL = 3;
        var goals = new Dictionary<string, FireIceLevelGoals> { [A] = GOALS with { PairedZone = B }, [B] = GOALS,
            [RACE] = GOALS with { CompletionOnly = true } };
        var completed = new Dictionary<string, FireIceLevelRecord> { [A] = MET, [RACE] = new(true, NONE, NONE, NONE, NONE, NONE) };
        Assert.AreEqual(BONUS_ONLY, FireIceLevelGoals.CountPerfect(goals, completed));
        completed[B] = MET with { BestSeconds = LATE };
        Assert.AreEqual(BONUS_ONLY, FireIceLevelGoals.CountPerfect(goals, completed));
        completed[B] = MET;
        Assert.AreEqual(ALL, FireIceLevelGoals.CountPerfect(goals, completed));
        completed[A] = MET with { Completed = false };
        Assert.AreEqual(ALL - BONUS_ONLY, FireIceLevelGoals.CountPerfect(goals, completed));
    }
}
