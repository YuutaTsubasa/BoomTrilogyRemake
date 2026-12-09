using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class CrystalAdventureRunChecks
{
    private const float SHIELD_LEFT = .1f, SHIELD_RIGHT = .12f, HAZARD_LEFT = .2f, HAZARD_RIGHT = .3f, FAR_EXIT = 3f;
    private const float FALL_LIMIT = -3f;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AShieldAbsorbsOneHitWithoutRemovingRingsOrRespawning(bool withRing)
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var exit = GOAL with { Exit = _Bounds(FAR_EXIT, EDGE) };
        var damage = new PlanarDamageRules([_Bounds(HAZARD_LEFT, HAZARD_RIGHT)], FALL_LIMIT, FIRST);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, exit, withRing ? [EARLY] : [],
            damage, shields: [_Bounds(SHIELD_LEFT, SHIELD_RIGHT)]);

        run.Step(new(FULL, false));

        Assert.IsTrue(run.CollectedShield(FIRST));
        Assert.IsFalse(run.Shielded);
        Assert.AreEqual(withRing ? ONE_RING : FIRST, run.Rings);
        Assert.AreEqual(HAZARD_LEFT - RADIUS, run.Motion.Feet.X);
        Assert.IsFalse(slot.Occupied);

        run.Step(new(FULL, false));

        Assert.AreEqual(FIRST, run.Rings);
        Assert.IsFalse(run.Shielded);
        Assert.AreEqual(withRing ? HAZARD_LEFT - RADIUS : ZERO, run.Motion.Feet.X);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ACheckpointRestoresHeldOrSpentShieldsWithoutMakingThePickupAvailable(bool spent)
    {
        const string LAYOUT = "shield-layout";
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var exit = GOAL with { Exit = _Bounds(FAR_EXIT, EDGE) };
        var checkpoint = new PlanarCheckpoint(LATE, Vector2.Zero);
        PlanarDamageRules? damage = spent ? new([_Bounds(HAZARD_LEFT, HAZARD_RIGHT)], FALL_LIMIT, FRAME_LIMIT) : null;
        var run = Run();
        run.Step(new(FULL, false));
        run.Step(new(FULL, false));

        var resumed = Run().RestoreCheckpoint();
        Assert.AreEqual(FIRST, resumed.ActiveCheckpoint);
        Assert.AreEqual(!spent, resumed.Shielded);
        Assert.IsTrue(resumed.CollectedShield(FIRST));
        Assert.AreEqual(FIRST, resumed.Rings);

        resumed.Step(new(FULL, false));
        Assert.AreEqual(!spent, resumed.Shielded);
        Assert.IsTrue(resumed.CollectedShield(FIRST));

        CrystalAdventureRun Run() => new(START, TUNING, new([FLOOR]), BODY, slot, exit, [], damage,
            checkpoints: [checkpoint], checkpointLayout: LAYOUT, shields: [EARLY]);
    }

    [TestMethod]
    public void AShieldCannotPreventAFallRespawn()
    {
        const float LEDGE_X = .5f, FALL = -.01f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var exit = GOAL with { Exit = _Bounds(FAR_EXIT, EDGE) };
        var ledge = FLOOR with { End = new(LEDGE_X, ZERO) };
        var damage = new PlanarDamageRules([], FALL, FRAME_LIMIT);
        var run = new CrystalAdventureRun(START, TUNING, new([ledge]), BODY, slot, exit, [], damage, shields: [EARLY]);

        run.Step(new(FULL, false));
        Assert.IsTrue(run.Shielded);
        run.Step(new(FULL, false));

        Assert.AreEqual(START, run.Motion);
        Assert.IsFalse(run.Shielded);
        Assert.IsTrue(run.CollectedShield(FIRST));
    }
}
