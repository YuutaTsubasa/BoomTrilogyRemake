using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Boom.Remake.Player.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class LevelSessionChecks
{
    private const string TOMB = "level01_lyricstomb", HUB = "Hub01_ExcavationSite", ROAD = "Road_H1-R2", MOVIE = "L01-11", EXIT = "exit";
    private const string START = "start", RETURN = "return", RING = "ring#1", TOMB_SCENE = "rol.scene.lyrics-tomb", HUB_SCENE = "rol.scene.hub01-excavationsite";
    private const string TOMB_STAGE = "rol.level.level01-lyricstomb", HUB_STAGE = "rol.level.hub01-excavationsite", SONIC = "rol.model.sonic", TAILS = "rol.model.tails";
    private const string KNUCKLES = "rol.model.knuckles", AMY = "rol.model.amy", SWORDSMAN = "rol.model.commando-swordsman";
    private const int HUB_RETURN = 20, ENOUGH = 600, SETTLE = 60, ONE = 1, LEVELS = 3;
    private const float GROUND = 0f, WIDE = 10f, LIFT = 2f, AHEAD = 8f, FULL = 1f, HUB_Y = 100f;

    [TestMethod]
    public void RunningToAnExitSkipsItsMovieAndKeepsRoamingTheNextLevel()
    {
        var session = LevelCapture.Prepare(_Stage, TOMB, LevelStage.LEVEL_START, ENOUGH, run: true);

        Assert.AreEqual(ROAD, session.Level);
        Assert.HasCount(LEVELS - ONE, session.Travel.Trail);
        Assert.IsNull(session.Travel.Movie);
        Assert.AreEqual(LEVELS, session.Travel.Rings);
        Assert.AreEqual(LyricSession.ARENA_RUN_CLIP, session.Clip);
    }

    [TestMethod]
    public void AStandingHeroIdlesWhereTheSavePointPutsIt()
    {
        var session = LevelCapture.Prepare(_Stage, HUB, HUB_RETURN, SETTLE, run: false);

        Assert.AreEqual(HUB, session.Level);
        Assert.AreEqual(HUB_Y, session.Player.Feet.Y);
        Assert.AreEqual(LyricSession.ARENA_IDLE_CLIP, session.Clip);
        Assert.AreEqual(SETTLE, session.Ticks);
        Assert.HasCount(ONE, session.Rings);
    }

    [TestMethod]
    public void RoamingNeedsOnlyTheStagesScenesAndHeroesNotTheSwordsman()
    {
        string[] bundle = [TOMB_STAGE, HUB_STAGE, TOMB_SCENE, HUB_SCENE, SONIC, TAILS, KNUCKLES, AMY];

        LevelSession.Check(bundle.Contains, HUB);
        LevelSession.Check(bundle.Contains, TOMB);
        CollectionAssert.DoesNotContain(LevelSession.Needs(HUB).ToArray(), SWORDSMAN);
        CollectionAssert.Contains(LyricVisuals.Needs(TOMB, swordsmen: true).ToArray(), SWORDSMAN);
        var error = Assert.Throws<InvalidDataException>(() => LevelSession.Check(bundle.Where(id => id != AMY).Contains, HUB));
        StringAssert.Contains(error.Message, AMY);
    }

    [TestMethod]
    public void EachLevelDrawsItsOwnLinkedScene()
    {
        Assert.AreEqual(TOMB_SCENE, LyricVisuals.SceneId(TOMB));
        Assert.AreEqual(HUB_SCENE, LyricVisuals.SceneId(HUB));
    }

    private static LevelStage _Stage(string level)
    {
        var y = level == HUB ? HUB_Y : GROUND;
        var (next, savepoint, movie) = level == TOMB
            ? (HUB, HUB_RETURN, MOVIE)
            : level == HUB
                ? (ROAD, LevelStage.LEVEL_START, (string?)null)
                : (TOMB, LevelStage.LEVEL_START, null);
        return new(LevelStage.SCHEMA, level, new(
        [
            new(new(-WIDE, y - WIDE, GROUND), new(WIDE, y - WIDE, GROUND), new(WIDE, y + WIDE, GROUND)),
            new(new(-WIDE, y - WIDE, GROUND), new(WIDE, y + WIDE, GROUND), new(-WIDE, y + WIDE, GROUND)),
        ], []),
        level == ROAD ? [] : [new(EXIT, [new(new(GROUND, y + AHEAD, GROUND), Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, -Vector3.One with { Z = GROUND }, Vector3.One * LIFT)], movie, next, savepoint)],
        [new(START, LevelStage.LEVEL_START, new(GROUND, y, LIFT), GROUND), new(RETURN, HUB_RETURN, new(GROUND, y, LIFT), GROUND)],
        new([new ChaseRing(RING, new(GROUND, y + AHEAD / LIFT, FULL))]));
    }
}
