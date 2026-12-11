using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class CrystalAdventureRunChecks
{
    [TestMethod]
    public void TheTeleporterUsesThePositionAtTheStartOfTheInteraction()
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var goal = GOAL with { Exit = _Bounds(EXIT_START, EDGE), TeleporterDepth = ZERO };
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, goal, [EARLY]);
        run.Step(new(FULL, false, InteractPressed: true));
        run.Step(default);
        Assert.IsNull(run.Clear);
        Assert.IsFalse(slot.Occupied);
        var feet = run.Motion.Feet;

        run.Step(new(FULL, true, InteractPressed: true));

        Assert.AreEqual(feet, run.ExitContact);
        Assert.AreEqual(feet, run.Motion.Feet);
        Assert.AreEqual(ONE_RING, run.Clear?.MostRings);
        Assert.IsTrue(slot.Occupied);
        Assert.IsFalse(new SaveSlotFiles(_directory.FullName, CRYSTAL, FIRST).Occupied);
    }

    [TestMethod]
    [DataRow(8.99f, true)]
    [DataRow(-9f, false)]
    [DataRow(9f, false)]
    public void TheTeleporterRequiresThePlayerOnANearbyPlane(float depth, bool reachable)
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var goal = GOAL with { Exit = _Bounds(-EDGE, EDGE), TeleporterDepth = ZERO };
        var run = new CrystalAdventureRun(START with { Depth = depth }, TUNING, new([FLOOR]), BODY, slot, goal, []);
        run.Step(new(ZERO, false, InteractPressed: true));
        Assert.AreEqual(reachable, run.Clear.HasValue);
        Assert.AreEqual(reachable, slot.Occupied);
    }
}
