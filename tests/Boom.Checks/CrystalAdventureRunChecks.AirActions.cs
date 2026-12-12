using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class CrystalAdventureRunChecks
{
    private const int ONE_CHARGE = 1;
    private const float DASH_SPEED = 90f, DASH_TIME = .05f, HOMING_SPEED = 180f;
    private static PlanarMotionTuning AirMovement => TUNING with { AirActions = new(JUMP, DASH_SPEED, DASH_TIME, ONE_CHARGE,
        DASH_SPEED, -DASH_SPEED, DASH_TIME, ONE_CHARGE, SPEED) };

    [TestMethod]
    public void SwitchingAwayAndBackInMidairKeepsSpentActions()
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var run = new CrystalAdventureRun(new(Vector2.UnitY, Vector2.Zero, false), AirMovement, new([]), BODY, slot,
            GOAL with { Exit = _Bounds(EDGE, EDGE) }, [], actors: [new(RUNNER, AirMovement), new(FLYER, TUNING)]);
        var action = new PlanarMotionInput(ZERO, true, AttackPressed: true);
        run.Step(action);
        Assert.AreEqual(DASH_SPEED, run.Motion.Velocity.X);
        run.Step(new(ZERO, false, SwitchPressed: true));
        run.Step(action with { SwitchPressed = true });
        Assert.AreEqual(RUNNER, run.ActorName);
        Assert.IsLessThan(DASH_SPEED, run.Motion.Velocity.X);
        Assert.IsLessThan(ZERO, run.Motion.Velocity.Y);
        Assert.IsTrue(run.Motion.Air.DoubleJumped);
        Assert.AreEqual(ONE_CHARGE, run.Motion.Air.HorizontalUsed);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PassageRestoresChargesOnlyAtASupportedDestination(bool grounded)
    {
        var initial = new PlanarMotion(Vector2.UnitY, Vector2.Zero, false, Air: new(ONE_CHARGE, FIRST, ZERO, ONE_CHARGE, ONE_CHARGE, true));
        var destination = new Vector2(EDGE, grounded ? ZERO : FULL);
        var link = new PlanarPassage(new(initial.Feet, initial.Feet), destination);
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var run = new CrystalAdventureRun(initial, AirMovement, new([FLOOR]), BODY, slot, GOAL, [], passages: [link]);
        run.Step(new(ZERO, false, InteractPressed: true));
        Assert.AreEqual(destination, run.Motion.Feet);
        Assert.AreEqual(grounded, run.Motion.Grounded);
        Assert.AreEqual(grounded ? FIRST : ONE_CHARGE, run.Motion.Air.HorizontalUsed);
        Assert.AreEqual(grounded ? FIRST : ONE_CHARGE, run.Motion.Air.VerticalUsed);
        Assert.AreEqual(!grounded, run.Motion.Air.DoubleJumped);
    }

    [TestMethod]
    public void GroundContactDuringHomingRestoresTheNextJumpsAirActions()
    {
        var below = -Vector2.UnitY;
        var rules = new PlanarHomingRules(EDGE, HOMING_SPEED, JUMP, FRAME_LIMIT, [new(below, below)]);
        var spent = new PlanarAirState(ONE_CHARGE, FIRST, ZERO, ONE_CHARGE, ONE_CHARGE, true);
        var initial = new PlanarMotion(Vector2.UnitY, Vector2.Zero, false, Air: spent);
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var run = new CrystalAdventureRun(initial, AirMovement, new([FLOOR]), BODY, slot, GOAL with { Exit = _Bounds(EDGE, EDGE) }, [], homing: rules);
        run.Step(new(ZERO, true));
        Assert.IsTrue(run.Motion.Grounded);
        Assert.AreEqual(FIRST, run.Motion.Air.HorizontalUsed);
        Assert.AreEqual(FIRST, run.Motion.Air.VerticalUsed);
        Assert.IsFalse(run.Motion.Air.DoubleJumped);
        run.Step(new(ZERO, true));
        run.Step(new(FULL, false, AttackPressed: true));
        Assert.AreEqual(DASH_SPEED, run.Motion.Velocity.X);
    }
}
