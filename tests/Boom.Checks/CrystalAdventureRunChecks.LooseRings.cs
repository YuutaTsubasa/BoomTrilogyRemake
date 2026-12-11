using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class CrystalAdventureRunChecks
{
    private const float OFFSET_FLOOR = .3f;

    [TestMethod]
    [DataRow(false, ZERO)]
    [DataRow(false, OFFSET_FLOOR)]
    [DataRow(true, ZERO)]
    public void StationaryLargeRingDropsRespectTheFloorAndLifetime(bool expiresAtLaunch, float floorY)
    {
        const int DELAY = 2, LIFETIME = 8, GRACE = 4;
        const float LARGE_RING = .75f, SAFE_EXIT = 3f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var rules = new PlanarRingDropRules(ONE_RING, Vector2.Zero, Vector2.Zero, expiresAtLaunch ? FIRST : DELAY,
            expiresAtLaunch ? FIRST : LIFETIME, Vector2.Zero, ZERO, LARGE_RING);
        var floor = FLOOR with { Start = new(FLOOR.Start.X, floorY), End = new(FLOOR.End.X, floorY) };
        var run = new CrystalAdventureRun(START with { Feet = new(ZERO, floorY) }, TUNING, new([floor]), BODY, slot, GOAL with { Exit = _Bounds(SAFE_EXIT, EDGE) },
            [EARLY], new([LATE], -EDGE, GRACE, rules));
        run.Step(new(FULL, false));

        Assert.AreEqual(expiresAtLaunch ? FIRST : ONE_RING, run.LooseRings.Count());
        if (expiresAtLaunch)
            return;

        run.Step(default);
        Assert.AreEqual(floorY, run.LooseRings.Single().Min.Y);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void DamageOnlyScattersUnshieldedRingsAndRecoveryWaitsForItsDelay(bool shielded)
    {
        const int DELAY = 2, LIFETIME = 8, GRACE = 4;
        const float FALL_BELOW = -EDGE, SAFE_EXIT = 3f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var drops = new PlanarRingDropRules(ONE_RING, Vector2.One, Vector2.Zero, DELAY, LIFETIME, Vector2.Zero, FULL, RADIUS);
        var damage = new PlanarDamageRules([LATE], FALL_BELOW, GRACE, drops);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL with { Exit = _Bounds(SAFE_EXIT, EDGE) },
            [EARLY], damage, shields: shielded ? [EARLY] : []);

        run.Step(new(FULL, false));

        Assert.AreEqual(shielded ? ONE_RING : FIRST, run.Rings);
        Assert.AreEqual(shielded ? FIRST : ONE_RING, run.LooseRings.Count());
        Assert.IsFalse(run.Shielded);

        run.Step(default);
        Assert.AreEqual(shielded ? ONE_RING : FIRST, run.Rings);
        run.Step(default);
        Assert.AreEqual(ONE_RING, run.Rings);
        Assert.IsFalse(run.LooseRings.Any());
    }
}
