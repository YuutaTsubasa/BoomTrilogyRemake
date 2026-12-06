using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class OpeningRunChecks
{
    private const string INTRO = "intro", MIDDLE = "middle", LAST = "last", MUSIC = "chase", ARENA_MUSIC = "battle";
    private const int ZERO = 0, NEXT = 1, ENOUGH = 200;
    private const float LENGTH = 24, FORWARD = 1;

    [TestMethod]
    public void MoviesHoldTheRunAndTheChaseHandsSonicToTheArena()
    {
        var run = new OpeningRun(ChaseStoryChecks.Stage());
        Assert.AreEqual(OpeningPhase.Chase, run.Phase);
        Assert.AreEqual(INTRO, run.Movie);
        var waiting = run.Chase.State;
        Assert.IsNull(run.Step(new(ZERO, true), default));
        Assert.AreEqual(waiting, run.Chase.State);
        Assert.IsTrue(run.FinishMovie());
        Assert.AreEqual(MUSIC, run.Music);
        Assert.IsFalse(run.FinishMovie());

        var movies = new List<string>();
        var arrived = Enumerable.Range(ZERO, ENOUGH).Any(_ =>
        {
            if (run.Movie is string movie)
            {
                movies.Add(movie);
                Assert.IsTrue(run.FinishMovie());
            }

            Assert.IsNull(run.Step(default, default));
            return run.Phase == OpeningPhase.Arena;
        });
        Assert.IsTrue(arrived);
        CollectionAssert.AreEqual(new[] { MIDDLE, LAST }, movies);
        Assert.AreEqual(ARENA_MUSIC, run.Music);
        Assert.IsNull(run.Movie);
        Assert.AreEqual(Vector3.UnitX * LENGTH, run.Feet);
        Assert.AreEqual(run.Chase.State.RingCount, run.Arena!.Fight.Rings);

        var restored = new OpeningRun(ChaseStoryChecks.Stage(), run.Chase.State);
        Assert.AreEqual(run.Phase, restored.Phase);
        Assert.AreEqual(run.Feet, restored.Feet);
        Assert.AreEqual(run.Arena.Fight.Tick, restored.Arena!.Fight.Tick);
        var tick = run.Arena.Fight.Tick;
        var input = new ArenaInput(FORWARD, ZERO, ZERO, Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false);
        Assert.IsNotNull(run.Step(default, input));
        Assert.IsNotNull(restored.Step(default, input));
        Assert.AreEqual(tick + NEXT, run.Arena.Fight.Tick);
        Assert.AreEqual(run.Arena.Fight.Tick, restored.Arena.Fight.Tick);
        Assert.AreEqual(run.Arena.Player, restored.Arena.Player);
        Assert.AreEqual(OpeningPhase.Arena, run.Phase);
    }
}
