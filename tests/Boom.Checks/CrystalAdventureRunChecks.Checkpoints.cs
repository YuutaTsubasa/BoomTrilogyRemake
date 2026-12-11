using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class CrystalAdventureRunChecks
{
    [TestMethod]
    public void NativePostsSaveInVisitOrderAndRememberVisitedPostsAfterReload()
    {
        const string LAYOUT = "post-order", NEAR = "near", FAR = "far", OTHER = "other-plane";
        const float DISTANT = 20f, FIRST_X = .5f, NEXT_X = 1f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var first = new Vector2(FIRST_X, ZERO);
        var next = new Vector2(NEXT_X, ZERO);
        var posts = new[] { new PlanarCheckpoint(new(next, next), first, new(FAR, ZERO, ZERO)),
            new PlanarCheckpoint(new(first, first), next, new(OTHER, DISTANT, DISTANT)),
            new PlanarCheckpoint(new(first, first), next, new(NEAR, ZERO, ZERO)) };
        var run = Run();
        run.Step(new(FULL, false));
        Assert.AreEqual(posts.Length - SELECTED, run.ActiveCheckpoint);
        run = Run().RestoreCheckpoint();
        Assert.AreEqual(next, run.Motion.Feet);
        run.Step(default);
        Assert.AreEqual(FIRST, run.ActiveCheckpoint);
        run = Run().RestoreCheckpoint();
        Assert.AreEqual(first, run.Motion.Feet);
        run.Step(default);
        Assert.AreEqual(FIRST, run.ActiveCheckpoint);
        Assert.IsFalse(new SaveSlotFiles(_directory.FullName, CRYSTAL, FIRST).Occupied);

        CrystalAdventureRun Run() => new(START with { Depth = ZERO }, TUNING, new([FLOOR]), BODY, slot,
            GOAL with { Exit = _Bounds(EDGE, EDGE) }, [], checkpoints: [.. posts], checkpointLayout: LAYOUT);
    }

    [TestMethod]
    public void PassingAcrossANativePostWithoutEndingInReachDoesNotSave()
    {
        const string LAYOUT = "post-crossing", NAME = "post";
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var post = new PlanarCheckpoint(EARLY, Vector2.Zero, new(NAME, ZERO, ZERO));
        var run = new CrystalAdventureRun(START with { Depth = ZERO }, TUNING, new([FLOOR]), BODY, slot,
            GOAL with { Exit = _Bounds(EDGE, EDGE) }, [], checkpoints: [post], checkpointLayout: LAYOUT);
        run.Step(new(FULL, false));
        Assert.IsFalse(slot.Occupied);
    }

    [TestMethod]
    [DataRow(ZERO, true)]
    [DataRow(SNAP, false)]
    public void RestoringACheckpointAllowsAnImmediateJumpOnlyOnTheSurface(float height, bool supported)
    {
        const string LAYOUT = "checkpoint-support";
        const float RESUME = 1f, GOAL_LEFT = 3f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var checkpoint = new PlanarCheckpoint(EARLY, new(RESUME, height));
        var goal = GOAL with { Exit = _Bounds(GOAL_LEFT, EDGE) };
        Run().Step(new(FULL, false));

        var resumed = Run().RestoreCheckpoint();
        Assert.AreEqual(checkpoint.Spawn, resumed.Motion.Feet);
        Assert.AreEqual(supported, resumed.Motion.Grounded);
        resumed.Step(new(ZERO, true));

        Assert.AreEqual(supported, resumed.Motion.Feet.Y > height);

        CrystalAdventureRun Run() => new(START, TUNING, new([FLOOR]), BODY, slot, goal, [],
            checkpoints: [checkpoint], checkpointLayout: LAYOUT);
    }
}
