using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ProximityAnimationChecks
{
    private const float RADIUS = 6f, SOURCE_RATE = .5f, OPEN = 14f, CLOSE = 20f, IDLE = 8f, FIRST = 0f;
    private const long ENTER = 30, LEAVE = 35, STEP = 1;
    private static readonly Vector3 ORIGIN = new(RADIUS, OPEN, CLOSE);
    private static readonly Vector3 EDGE = ORIGIN + Vector3.UnitZ * RADIUS;
    private static readonly Vector3 OUTSIDE = EDGE with { Z = MathF.BitIncrement(EDGE.Z) };

    [TestMethod]
    public void TheRangeIncludesItsEdgeAndKeepsTheStartUntilTheActorLeaves()
    {
        var motion = new ProximityAnimation(RADIUS, SOURCE_RATE, OPEN, CLOSE);
        Assert.IsNull(motion.Advance(null, ENTER, OUTSIDE, ORIGIN));
        var active = motion.Advance(null, ENTER, EDGE, ORIGIN);
        Assert.AreEqual(new ProximityCycle(ENTER, true), active);
        Assert.AreEqual(active, motion.Advance(active, ENTER + STEP, ORIGIN, ORIGIN));
        Assert.AreEqual((ProximityClip.Open, SOURCE_RATE), motion.Sample(active, ENTER + STEP));
        var closing = motion.Advance(active, LEAVE, OUTSIDE, ORIGIN);
        Assert.AreEqual(new ProximityCycle(LEAVE, false), closing);
        Assert.AreEqual((ProximityClip.Close, FIRST), motion.Sample(closing, LEAVE));
        Assert.AreEqual(new ProximityCycle(LEAVE + STEP, true), motion.Advance(closing, LEAVE + STEP, EDGE, ORIGIN));
    }

    [TestMethod]
    public void CompletedOpeningHoldsTheFinalPoseOrWrapsOnlyTheIdleClip()
    {
        var portal = new ProximityAnimation(RADIUS, SOURCE_RATE, OPEN, CLOSE);
        var slingshot = new ProximityAnimation(RADIUS, SOURCE_RATE, OPEN, CLOSE, IDLE);
        var edge = ENTER + (long)(OPEN / SOURCE_RATE);
        var loop = (long)(IDLE / SOURCE_RATE);
        var saved = new ProximityCycle(ENTER, true);
        Assert.AreEqual((ProximityClip.Open, FIRST), portal.Sample(null, edge));
        Assert.AreEqual((ProximityClip.Open, OPEN), portal.Sample(saved, edge + loop));
        Assert.AreEqual((ProximityClip.Open, OPEN - SOURCE_RATE), slingshot.Sample(saved, edge - STEP));
        Assert.AreEqual((ProximityClip.Idle, FIRST), slingshot.Sample(saved, edge));
        Assert.AreEqual((ProximityClip.Idle, SOURCE_RATE), slingshot.Sample(saved, edge + loop + STEP));
    }

    [TestMethod]
    public void AClosedMachineDropsItsCycleExactlyAtTheLastSourceFrame()
    {
        var motion = new ProximityAnimation(RADIUS, SOURCE_RATE, OPEN, CLOSE);
        var saved = new ProximityCycle(LEAVE, false);
        var end = LEAVE + (long)(CLOSE / SOURCE_RATE);
        Assert.AreEqual(saved, motion.Advance(saved, end - STEP, OUTSIDE, ORIGIN));
        Assert.AreEqual((ProximityClip.Close, CLOSE - SOURCE_RATE), motion.Sample(saved, end - STEP));
        Assert.IsNull(motion.Advance(saved, end, OUTSIDE, ORIGIN));
        Assert.AreEqual((ProximityClip.Close, CLOSE), motion.Sample(saved, end + STEP));
    }

    [TestMethod]
    public void InvalidClockAndClipDurationsAreRejectedWhenImporting()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ProximityAnimation(float.NaN, SOURCE_RATE, OPEN, CLOSE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ProximityAnimation(-RADIUS, SOURCE_RATE, OPEN, CLOSE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ProximityAnimation(RADIUS, FIRST, OPEN, CLOSE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ProximityAnimation(RADIUS, SOURCE_RATE, float.PositiveInfinity, CLOSE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ProximityAnimation(RADIUS, SOURCE_RATE, OPEN, -CLOSE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ProximityAnimation(RADIUS, SOURCE_RATE, OPEN, CLOSE, FIRST));
    }
}
