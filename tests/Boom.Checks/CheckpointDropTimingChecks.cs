using System.Text.Json;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CheckpointDropTimingChecks
{
    private const int BLACK = 30, REVEAL = 30, HOLD = 60, FADE = 15, FRAMES = 76, STEP = 1, IMMEDIATE = 0;
    private const int ACTOR = BLACK + REVEAL, FADING = ACTOR + HOLD, LANDING = ACTOR + FRAMES * 2;
    private const float RATE = .5f, OPAQUE = 1f, CLEAR = 0f;
    private static CheckpointDropTiming Beach => new(BLACK, REVEAL, HOLD, FADE, FRAMES, RATE);

    [TestMethod]
    public void BlueMattePrecedesTheFirstActorPoseAndFadesWhileTheActorLands()
    {
        var timing = Beach;
        Assert.AreEqual(BLACK, timing.BlackTicks);
        Assert.AreEqual(ACTOR, timing.ActorStart);
        Assert.AreEqual(FADING, timing.FadeStart);
        Assert.AreEqual(FADE, timing.FadeTicks);
        Assert.AreEqual(LANDING, timing.Duration);
        Assert.AreEqual(CLEAR, timing.ActorTimeInFrames(BLACK));
        Assert.AreEqual(CLEAR, timing.ActorTimeInFrames(ACTOR));
        Assert.AreEqual(RATE, timing.ActorTimeInFrames(ACTOR + STEP));
        Assert.AreEqual(OPAQUE, timing.MatteOpacity(FADING));
        Assert.AreEqual((float)(FADE - STEP) / FADE, timing.MatteOpacity(FADING + STEP));
        Assert.AreEqual(CLEAR, timing.MatteOpacity(FADING + FADE));
        Assert.AreEqual((float)FRAMES, timing.ActorTimeInFrames(int.MaxValue));
    }

    [TestMethod]
    public void SavedElapsedTickRecreatesThePoseAndReleasesOnTheSameTick()
    {
        var restored = JsonSerializer.Deserialize<int>(JsonSerializer.Serialize(FADING + STEP));
        var timing = Beach;
        Assert.AreEqual(timing.MatteOpacity(FADING + STEP), timing.MatteOpacity(restored));
        Assert.AreEqual(timing.ActorTimeInFrames(FADING + STEP), timing.ActorTimeInFrames(restored));
        Assert.AreEqual(restored + STEP, timing.Next(restored));
        Assert.AreEqual(LANDING - STEP, timing.Next(LANDING - STEP - STEP));
        Assert.IsNull(timing.Next(LANDING - STEP));
        Assert.IsNull(timing.Next(int.MaxValue));
    }

    [TestMethod]
    public void FadeOutCanOutlastAShortActorClip()
    {
        var timing = new CheckpointDropTiming(IMMEDIATE, IMMEDIATE, HOLD, FADE, STEP, RATE);
        Assert.AreEqual(HOLD + FADE, timing.Duration);
        Assert.AreEqual((float)STEP, timing.ActorTimeInFrames(HOLD));
        Assert.AreEqual(OPAQUE, timing.MatteOpacity(HOLD));
    }

    [TestMethod]
    public void InvalidDurationsAndInvalidSavedTicksAreRejected()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CheckpointDropTiming(-STEP, REVEAL, HOLD, FADE, FRAMES, RATE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CheckpointDropTiming(BLACK, -STEP, HOLD, FADE, FRAMES, RATE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CheckpointDropTiming(BLACK, REVEAL, -STEP, FADE, FRAMES, RATE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CheckpointDropTiming(BLACK, REVEAL, HOLD, IMMEDIATE, FRAMES, RATE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CheckpointDropTiming(BLACK, REVEAL, HOLD, FADE, float.NaN, RATE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CheckpointDropTiming(BLACK, REVEAL, HOLD, FADE, FRAMES, CLEAR));
        Assert.ThrowsExactly<OverflowException>(() => new CheckpointDropTiming(int.MaxValue, REVEAL, HOLD, FADE, FRAMES, RATE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Beach.Next(-STEP));
    }
}
