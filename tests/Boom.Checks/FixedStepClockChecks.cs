using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class FixedStepClockChecks
{
    private const int FIRST = 0, ONE = 1, MAX_STEPS = 12, DISPLAY_HERTZ = 143;
    private const int FRAME_MILLISECONDS = 25, STALL_SECONDS = 2;
    private const float EMPTY = 0f, HALF = 0.5f, FULL = 1f;

    [TestMethod]
    public void AnUnevenDisplayRefreshStillProducesSixtyTicksPerSecond()
    {
        var clock = new FixedStepClock();
        var steps = Enumerable.Range(FIRST, DISPLAY_HERTZ).Sum(frame =>
        {
            var start = frame * TimeSpan.TicksPerSecond / DISPLAY_HERTZ;
            var end = (frame + ONE) * TimeSpan.TicksPerSecond / DISPLAY_HERTZ;
            clock.AddFrame(TimeSpan.FromTicks(end - start));
            return clock.TryTakeStep() ? ONE : FIRST;
        });
        Assert.AreEqual(FixedStepClock.HERTZ, steps);
        Assert.AreEqual(EMPTY, clock.Fraction);
        Assert.IsFalse(clock.TryTakeStep());
    }

    [TestMethod]
    public void CapsALongFrameAndPreservesTheFractionFromThePriorFrame()
    {
        var clock = new FixedStepClock();
        clock.AddFrame(TimeSpan.FromMilliseconds(FRAME_MILLISECONDS));
        Assert.IsTrue(clock.TryTakeStep());
        Assert.AreEqual(HALF, clock.Fraction);
        Assert.IsFalse(clock.TryTakeStep());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => clock.AddFrame(TimeSpan.FromTicks(-ONE)));
        clock.AddFrame(TimeSpan.FromSeconds(STALL_SECONDS));
        Assert.AreEqual(FULL, clock.Fraction);
        Assert.IsTrue(Enumerable.Range(FIRST, MAX_STEPS).All(_ => clock.TryTakeStep()));
        Assert.IsFalse(clock.TryTakeStep());
        Assert.AreEqual(HALF, clock.Fraction);
    }
}
