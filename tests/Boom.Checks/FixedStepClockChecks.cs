using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class FixedStepClockChecks
{
    private const int FIRST_FRAME = 0, NEXT_FRAME = 1, STEP_TAKEN = 1, NO_STEP = 0, MAX_STEPS = 12, DISPLAY_HERTZ = 143;
    private const int FRAME_MILLISECONDS = 25, STALL_SECONDS = 2;
    private const float EMPTY = 0f, HALF = 0.5f, FULL = 1f;

    [TestMethod]
    public void AnUnevenDisplayRefreshStillProducesSixtyTicksPerSecond()
    {
        var clock = new FixedStepClock();
        var steps = Enumerable.Range(FIRST_FRAME, DISPLAY_HERTZ).Sum(frame =>
        {
            var start = frame * TimeSpan.TicksPerSecond / DISPLAY_HERTZ;
            var end = (frame + NEXT_FRAME) * TimeSpan.TicksPerSecond / DISPLAY_HERTZ;
            clock.AddFrame(TimeSpan.FromTicks(end - start));
            return clock.TryTakeStep() ? STEP_TAKEN : NO_STEP;
        });
        Assert.AreEqual(FixedStepClock.STEPS_PER_SECOND, steps);
        Assert.AreEqual(EMPTY, clock.Fraction);
        Assert.IsFalse(clock.TryTakeStep());
    }

    [TestMethod]
    public void ResetDropsPendingWholeStepsAndInterpolationFromThePreviousScreen()
    {
        var clock = new FixedStepClock();
        clock.AddFrame(TimeSpan.FromSeconds(STALL_SECONDS));
        clock.AddFrame(TimeSpan.FromMilliseconds(FRAME_MILLISECONDS));
        clock.Reset();
        Assert.IsFalse(clock.TryTakeStep());
        Assert.AreEqual(EMPTY, clock.Fraction);
        clock.AddFrame(TimeSpan.FromMilliseconds(FRAME_MILLISECONDS));
        Assert.IsTrue(clock.TryTakeStep());
        Assert.AreEqual(HALF, clock.Fraction);
    }

    [TestMethod]
    public void CapsALongFrameAndPreservesTheFractionFromThePriorFrame()
    {
        var clock = new FixedStepClock();
        clock.AddFrame(TimeSpan.FromMilliseconds(FRAME_MILLISECONDS));
        Assert.IsTrue(clock.TryTakeStep());
        Assert.AreEqual(HALF, clock.Fraction);
        Assert.IsFalse(clock.TryTakeStep());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => clock.AddFrame(-TimeSpan.FromMilliseconds(FRAME_MILLISECONDS)));
        clock.AddFrame(TimeSpan.FromSeconds(STALL_SECONDS));
        Assert.AreEqual(FULL, clock.Fraction);
        Assert.IsTrue(Enumerable.Range(FIRST_FRAME, MAX_STEPS).All(_ => clock.TryTakeStep()));
        Assert.IsFalse(clock.TryTakeStep());
        Assert.AreEqual(HALF, clock.Fraction);
    }
}
