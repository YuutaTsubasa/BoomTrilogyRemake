using System.Collections.Immutable;
using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LevelRoamChecks
{
    private const string LEVEL = "level", NEXT = "next level", EXIT = "exit", START = "start", RETURN = "return", ON_PATH = "on path#1", BEHIND = "behind#2";
    private const string HIGH_CROWN = "L01_S06_Crown_01", EARLIER_CROWN = "L01_S01_Crown_01";
    private const int RETURN_POINT = 20, NONE = 0, LIMIT = 600, ONE = 1, BANKED = 7;
    private const float GROUND = 0f, WIDE = 10f, LIFT = 2f, AHEAD = 8f, FULL = 1f, PIT = -40f, GAP = 30f, JUST_INSIDE = 1.45f;
    private const string STUCK = "The hero never reached the expected state.";
    private static readonly ArenaInput RUN = new ArenaInput(FULL, GROUND, GROUND,
        Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false);

    [TestMethod]
    public void TheHeroStartsAtTheSavePointAndStopsAtTheExit()
    {
        var roam = new LevelRoam(_Stage(), RETURN_POINT);
        Assert.AreEqual(RETURN, roam.Respawn.Name);

        var exit = _Run(roam, RUN);

        Assert.AreEqual(NEXT, exit.Level);
        Assert.AreEqual(RETURN_POINT, exit.Savepoint);
        Assert.AreEqual(exit, roam.Step(RUN));
    }

    [TestMethod]
    public void RingsOnThePathAreBankedOnceOnTopOfTheCarriedCount()
    {
        var roam = new LevelRoam(_Stage(), RETURN_POINT, BANKED);

        _Run(roam, RUN);

        Assert.IsTrue(roam.Collected.SetEquals([ON_PATH]));
        Assert.AreEqual(BANKED + ONE, roam.Rings);
        Assert.Throws<ArgumentOutOfRangeException>(() => new LevelRoam(_Stage(), RETURN_POINT, LevelRoam.MAX_RINGS + ONE));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LevelRoam(_Stage(), RETURN_POINT, -ONE));
    }

    [TestMethod]
    public void TheRingBankStopsAtItsLimit()
    {
        var roam = new LevelRoam(_Stage(), RETURN_POINT, LevelRoam.MAX_RINGS);

        _Run(roam, RUN);

        Assert.AreEqual(LevelRoam.MAX_RINGS, roam.Rings);
    }

    [TestMethod]
    public void CrownsAreTakenAtTheCurrentHerosPelvisOnTopOfTheCarriedOnes()
    {
        var carried = ImmutableSortedSet.Create(StringComparer.Ordinal, EARLIER_CROWN);
        var sonic = new LevelRoam(_Stage(), RETURN_POINT, crowns: carried);
        var knuckles = new LevelRoam(_Stage(), RETURN_POINT, crowns: carried, hero: LyricHero.Knuckles);

        _Run(sonic, RUN);
        _Run(knuckles, RUN);

        CollectionAssert.AreEqual(new[] { EARLIER_CROWN }, sonic.Crowns.ToArray());
        CollectionAssert.AreEqual(new[] { EARLIER_CROWN, HIGH_CROWN }, knuckles.Crowns.ToArray());
        Assert.AreEqual(LyricHero.Knuckles, knuckles.Player.Hero);
    }

    [TestMethod]
    public void FallingIntoAPitReturnsToTheArrival()
    {
        var roam = new LevelRoam(_Stage(), LevelStage.LEVEL_START, hero: LyricHero.Tails);
        var arrival = roam.Respawn.Spawn;

        Enumerable.Range(NONE, LIMIT).ToList().ForEach(_ => roam.Step(RUN with { Forward = -FULL }));

        Assert.IsNull(roam.Exit);
        Assert.IsLessThan(arrival.Y + FULL, roam.Player.Feet.Y);
        Assert.IsGreaterThan(PIT, roam.Player.Feet.Z);
        Assert.AreEqual(LyricHero.Tails, roam.Player.Hero);
    }

    [TestMethod]
    public void StagesSurviveTheirJsonAndRefuseUnknownSavePoints()
    {
        using var cooked = new MemoryStream();
        _Stage().Write(cooked);
        cooked.Position = NONE;
        var stage = LevelStage.Read(cooked);

        Assert.AreEqual(NEXT, stage.Exits.Single().Level);
        Assert.HasCount(_Stage().Rings.Items.Length, stage.Rings.Items);
        Assert.AreEqual(HIGH_CROWN, stage.Crowns.Single().Stat);
        Assert.IsTrue(stage.Exits.Single().Reached(new(GROUND, AHEAD, GROUND)));
        Assert.Throws<InvalidDataException>(() => stage.Arrival(RETURN_POINT + ONE));
    }

    private static LevelExit _Run(LevelRoam roam, ArenaInput input, int left = LIMIT)
    {
        Assert.IsGreaterThan(NONE, left, STUCK);
        return roam.Step(input) is {} exit ? exit : _Run(roam, input, left - ONE);
    }

    private static LevelStage _Stage() => new(LevelStage.SCHEMA, LEVEL, new(
    [
        new(new(-WIDE, -WIDE, GROUND), new(WIDE, -WIDE, GROUND), new(WIDE, WIDE + GAP, GROUND)),
        new(new(-WIDE, -WIDE, GROUND), new(WIDE, WIDE + GAP, GROUND), new(-WIDE, WIDE + GAP, GROUND)),
    ], []),
    [new(EXIT, [new(new(GROUND, AHEAD, GROUND), Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, -Vector3.One with { Z = GROUND }, Vector3.One * LIFT)], null, NEXT, RETURN_POINT)],
    [new(START, LevelStage.LEVEL_START, new(GROUND, -WIDE + FULL, LIFT), GROUND), new(RETURN, RETURN_POINT, new(GROUND, GROUND, LIFT), GROUND)],
    new([new ChaseRing(ON_PATH, new(GROUND, AHEAD / LIFT, FULL)), new ChaseRing(BEHIND, new(GROUND, -AHEAD, FULL))]),
    [new(HIGH_CROWN, new(GROUND, AHEAD / LIFT, LevelCrown.KNUCKLES_BIND_POSE_PELVIS_HEIGHT + JUST_INSIDE))]);
}
