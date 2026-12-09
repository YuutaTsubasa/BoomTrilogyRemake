using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class CrystalAdventureRunChecks
{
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
