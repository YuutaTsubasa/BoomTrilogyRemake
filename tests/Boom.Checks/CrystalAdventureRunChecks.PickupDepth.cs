using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class CrystalAdventureRunChecks
{
    [TestMethod]
    public void PlacedRingsUseTheResolvedFeetAndTheirOwnPlane()
    {
        const float OUTSIDE = 9f, INSIDE = -8.99f, UNREACHED = 3f;
        const int NEARBY = 1, WRONG_PLANE = 2;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var later = _Bounds(EXIT_END, FULL);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL with { Exit = _Bounds(UNREACHED, EDGE) },
            [EARLY, later, later], pickupDepths: [ZERO, INSIDE, OUTSIDE]);
        Assert.IsTrue(run.PickupVisible(NEARBY));
        Assert.IsFalse(run.PickupVisible(WRONG_PLANE));

        run.Step(new(FULL, false));
        Assert.IsFalse(run.CollectedPickup(FIRST));
        Assert.IsTrue(run.CollectedPickup(NEARBY));
        Assert.IsFalse(run.CollectedPickup(WRONG_PLANE));
        Assert.IsFalse(run.PickupVisible(NEARBY));
        run.Step(default);
        Assert.AreEqual(ONE_RING, run.Rings);
    }
}
