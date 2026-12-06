using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class OpeningPlayCheckChecks
{
    private const string LAST = "last", ARENA_MUSIC = "battle";
    private const int FIRST = 0, SECOND = 1;

    [TestMethod]
    public void TheVerifierAcceptsAnArrivingChaseWithItsOwnTotals()
    {
        var stage = ChaseStoryChecks.Stage();
        var run = OpeningPlayCheck.Chase(stage);
        Assert.AreEqual(OpeningPhase.Arena, run.Phase);
        Assert.AreEqual(ChaseStoryState.STARTING_RINGS + run.Chase.State.Rings.Count, run.Arena!.Fight.Rings);
        Assert.AreEqual(OpeningPhase.Arena, OpeningPlayCheck.Chase(stage, run).Phase);
    }

    [TestMethod]
    public void TheVerifierRejectsAChaseThatNeverArrivesOrDiffersBetweenRuns()
    {
        var stage = ChaseStoryChecks.Stage();
        var stranded = stage with { Films = [stage.Films[FIRST], new ChaseFilmCue(LAST, ARENA_MUSIC, stage.Films[SECOND].Trigger, FIRST)] };
        Assert.ThrowsExactly<InvalidDataException>(() => OpeningPlayCheck.Chase(stranded));
        Assert.ThrowsExactly<InvalidDataException>(() => OpeningPlayCheck.Chase(stage, new OpeningRun(stage)));
    }
}
