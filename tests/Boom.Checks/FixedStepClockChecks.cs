using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class FixedStepClockChecks
{
    private const int START = 0, FRAMES = 10, FRAME_MS = 100, BACKLOG = 5, MISS = 1;
    private const int FRAME_BUDGET = FixedStepClock.STEPS_PER_SECOND / FRAMES + MISS;
    private const float EMPTY = 0f;

    [TestMethod]
    public void KeepsSixtyStepsPerSecondWithNoDrift()
    {
        var clock = new FixedStepClock();
        var count = Enumerable.Range(START, FRAMES).Sum(_ =>
        {
            clock.AddFrame(TimeSpan.FromMilliseconds(FRAME_MS));
            return Enumerable.Range(START, FRAME_BUDGET).TakeWhile(_ => clock.TryTakeStep()).Count();
        });
        Assert.AreEqual(FixedStepClock.STEPS_PER_SECOND, count);
    }

    [TestMethod]
    public void CapsCatchUpAndClearsPendingTimeWhenChangingScene()
    {
        var clock = new FixedStepClock();
        clock.AddFrame(TimeSpan.FromMilliseconds(FRAME_MS), BACKLOG);
        var steps = clock.TakePendingSteps();
        Assert.AreEqual(BACKLOG, steps);

        clock.AddFrame(TimeSpan.FromMilliseconds(FRAME_MS), BACKLOG);
        clock.Reset();
        Assert.IsFalse(clock.TryTakeStep());
        Assert.AreEqual(EMPTY, clock.Fraction);
    }
}
