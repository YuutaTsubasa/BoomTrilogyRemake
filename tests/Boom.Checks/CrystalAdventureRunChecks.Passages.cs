using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class CrystalAdventureRunChecks
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnActorSpecificPassageRequiresTheMatchingAction(bool ability)
    {
        const float ARRIVAL = 2f, GOAL_LEFT = 3f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var link = new PlanarPassage(_Bounds(ZERO, PICKUP_START), new(ARRIVAL, ZERO), RUNNER, ability);
        var goal = GOAL with { Exit = _Bounds(GOAL_LEFT, EDGE) };
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, goal, [],
            actors: [new(FLYER, TUNING), new(RUNNER, TUNING)], passages: [link]);
        var activate = default(PlanarMotionInput) with { AttackPressed = ability, InteractPressed = !ability };
        var wrongButton = default(PlanarMotionInput) with { AttackPressed = !ability, InteractPressed = ability };

        run.Step(activate);
        Assert.AreEqual(Vector2.Zero, run.Motion.Feet);
        run.Step(wrongButton with { SwitchPressed = true });
        Assert.AreEqual(RUNNER, run.ActorName);
        Assert.AreEqual(Vector2.Zero, run.Motion.Feet);
        run.Step(default(PlanarMotionInput) with { SwitchPressed = true });
        run.Step(activate with { SwitchPressed = true });

        Assert.AreEqual(RUNNER, run.ActorName);
        Assert.AreEqual(link.Destination, run.Motion.Feet);
        Assert.IsNull(run.HomingTarget);
    }

    [TestMethod]
    public void ADisallowedAbilityPassageDoesNotConsumeHoming()
    {
        const float ARRIVAL = 2f, TARGET_X = 4f, RANGE = 5f, CHASE_SPEED = 60f, REBOUND = 8f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var link = new PlanarPassage(_Bounds(ZERO, PICKUP_START), new(ARRIVAL, ZERO), RUNNER, UseAbility: true);
        var target = new PlanarTriggerBounds(new(TARGET_X, ZERO), new(TARGET_X, EDGE));
        var homing = new PlanarHomingRules(RANGE, CHASE_SPEED, REBOUND, FRAME_LIMIT, [target]);
        var start = new PlanarMotion(Vector2.UnitY, Vector2.Zero, false);
        var goal = GOAL with { Exit = _Bounds(TARGET_X, TARGET_X) };
        var run = new CrystalAdventureRun(start, TUNING, new([FLOOR]), BODY, slot, goal, [], homing: homing,
            actors: [new(FLYER, TUNING), new(RUNNER, TUNING)], passages: [link]);

        run.Step(default(PlanarMotionInput) with { AttackPressed = true });

        Assert.AreEqual(FIRST, run.HomingTarget);
        Assert.AreNotEqual(link.Destination, run.Motion.Feet);
        Assert.IsNull(run.Clear);
    }
}
