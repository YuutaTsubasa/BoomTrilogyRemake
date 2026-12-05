using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class WorldTravelChecks
{
    private const string TOMB = "level01_lyricstomb", HUB = "Hub01_ExcavationSite", ROAD = "Road_H1-R2", MOVIE = "L01-11", EXIT = "exit", START = "start", RETURN = "return";
    private const int HUB_RETURN = 20, NONE = 0, LIMIT = 600, ONE = 1;
    private const float GROUND = 0f, WIDE = 10f, LIFT = 2f, AHEAD = 8f, FULL = 1f, HUB_Y = 100f;
    private const string STUCK = "The hero never left the level.";
    private static readonly ArenaInput RUN = new(FULL, GROUND, GROUND);

    [TestMethod]
    public void ReachingAnExitPlaysItsMovieAndArrivesAtTheNextLevelsSavePoint()
    {
        var loads = new List<string>();
        var travel = new WorldTravel(level => { loads.Add(level); return _Stage(level); }, TOMB, LevelStage.LEVEL_START);

        var exit = _Leave(travel);

        Assert.AreEqual(HUB, exit.Level);
        Assert.AreEqual(MOVIE, travel.Movie);
        Assert.AreEqual(HUB, travel.Roam.Stage.Level);
        Assert.AreEqual(RETURN, travel.Roam.Respawn.Name);
        Assert.AreEqual(HUB_Y, travel.Roam.Player.Feet.Y);
        Assert.IsNull(travel.Step(RUN));
        Assert.AreEqual(HUB_Y, travel.Roam.Player.Feet.Y);
        Assert.IsFalse(travel.FinishMovie(START));
        Assert.IsTrue(travel.FinishMovie(MOVIE));
        Assert.AreEqual(ROAD, _Leave(travel).Level);
        CollectionAssert.AreEqual(new[] { TOMB, HUB, ROAD }, loads);
        Assert.HasCount(loads.Count - ONE, travel.Trail);
    }

    [TestMethod]
    public void AFailedLoadLeavesNoHalfMadeLevelChange()
    {
        var failures = ONE;
        var travel = new WorldTravel(level =>
        {
            if (level == HUB && failures-- > NONE)
                throw new IOException(HUB);

            return _Stage(level);
        }, TOMB, LevelStage.LEVEL_START);

        Assert.Throws<IOException>(() => _Leave(travel));
        Assert.IsEmpty(travel.Trail);
        Assert.IsNull(travel.Movie);
        Assert.AreEqual(TOMB, travel.Roam.Stage.Level);

        Assert.AreEqual(HUB, travel.Step(RUN)?.Level);
        Assert.HasCount(ONE, travel.Trail);
        Assert.AreEqual(MOVIE, travel.Movie);
        Assert.AreEqual(HUB, travel.Roam.Stage.Level);
    }

    [TestMethod]
    public void ALoaderThatReturnsTheWrongLevelIsRefused() =>
        Assert.Throws<InvalidDataException>(() => new WorldTravel(_ => _Stage(ROAD), TOMB, LevelStage.LEVEL_START));

    private static LevelExit _Leave(WorldTravel travel, int left = LIMIT)
    {
        Assert.IsGreaterThan(NONE, left, STUCK);
        return travel.Step(RUN) is {} exit ? exit : _Leave(travel, left - ONE);
    }

    private static LevelStage _Stage(string level)
    {
        var y = level == HUB ? HUB_Y : GROUND;
        var (next, savepoint, movie) = level == TOMB ? (HUB, HUB_RETURN, MOVIE) : (ROAD, LevelStage.LEVEL_START, (string?)null);
        return new(LevelStage.SCHEMA, level, new(
        [
            new(new(-WIDE, y - WIDE, GROUND), new(WIDE, y - WIDE, GROUND), new(WIDE, y + WIDE, GROUND)),
            new(new(-WIDE, y - WIDE, GROUND), new(WIDE, y + WIDE, GROUND), new(-WIDE, y + WIDE, GROUND)),
        ], []),
        [new(EXIT, [new(new(GROUND, y + AHEAD, GROUND), Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, -Vector3.One with { Z = GROUND }, Vector3.One * LIFT)], movie, next, savepoint)],
        [new(START, LevelStage.LEVEL_START, new(GROUND, y, LIFT), GROUND), new(RETURN, HUB_RETURN, new(GROUND, y, LIFT), GROUND)]);
    }
}
