using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class CrystalAdventureRunChecks
{
    private static readonly Vector2 LAUNCH_VELOCITY = new(4f, 12f);

    [TestMethod]
    public void ALaunchPadUsesFirstContactAndStopsGroundTravelForThatTick()
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var earlier = new PlanarLaunchPad(EARLY, LAUNCH_VELOCITY);
        var later = new PlanarLaunchPad(LATE, Vector2.UnitY);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL, [LATE],
            launchPads: [later, earlier]);

        run.Step(new(FULL, false));
        Assert.AreEqual(PICKUP_START, run.Motion.Feet.X);
        Assert.AreEqual(LAUNCH_VELOCITY, run.Motion.Velocity);
        Assert.IsFalse(run.Motion.Grounded);
        Assert.IsFalse(run.CollectedPickup(FIRST));
        Assert.IsNull(run.Clear);

        run.Step(default);
        Assert.IsGreaterThan(ZERO, run.Motion.Feet.Y);
        Assert.IsLessThan(LAUNCH_VELOCITY.Y, run.Motion.Velocity.Y);
    }

    [TestMethod]
    public void AStageExitBeforeThePadStillClears()
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL, [],
            launchPads: [new(LATE, LAUNCH_VELOCITY)]);

        run.Step(new(FULL, false));

        Assert.IsNotNull(run.Clear);
        Assert.IsTrue(slot.Occupied);
    }
}
