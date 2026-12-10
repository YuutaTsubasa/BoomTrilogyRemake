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

    [TestMethod]
    public void APassageChangesCollisionAndCheckpointDepth()
    {
        const float FRONT = ZERO, BACK = 5f, FALL = -.25f, PIT = 8f, GOAL_X = 10f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var wall = new PlanarTerrainEdge(new(WALL, ZERO), new(WALL, EDGE), -Vector2.UnitX);
        var min = new Vector2(-EDGE);
        var max = new Vector2(EDGE);
        var terrain = new PlanarTerrain([], [new(min, max, FRONT, FRONT, [FLOOR, wall]), new(min, max, BACK, BACK, [FLOOR])], FRONT);
        var entrance = _Bounds(ZERO, WALL);
        var toPit = new PlanarPassage(entrance, new(PIT, ZERO), EntranceDepth: BACK, DestinationDepth: FRONT);
        var toBack = new PlanarPassage(entrance, Vector2.Zero, EntranceDepth: FRONT, DestinationDepth: BACK);
        var checkpoint = new PlanarCheckpoint(entrance, Vector2.Zero);
        var run = _DepthRun(slot, terrain, checkpoint, toPit, toBack);
        var interact = default(PlanarMotionInput) with { InteractPressed = true };

        Assert.AreEqual(FRONT, run.Motion.Depth);
        run.Step(interact);

        Assert.AreEqual(BACK, run.Motion.Depth);
        Assert.AreEqual(Vector2.Zero, run.Motion.Feet);
        Assert.IsTrue(run.Motion.Grounded);
        CollectionAssert.AreEqual(new[] { FLOOR }, run.ActiveTerrain.ToArray());

        run.Step(interact);
        Assert.AreEqual(FRONT, run.Motion.Depth);
        Assert.IsFalse(run.Motion.Grounded);

        Enumerable.Range(FIRST, FixedStepClock.STEPS_PER_SECOND).ToList().ForEach(_ => run.Step(default));

        Assert.AreEqual(BACK, run.Motion.Depth);
        Assert.AreEqual(Vector2.Zero, run.Motion.Feet);
        var resumed = _DepthRun(slot, terrain, checkpoint, toPit, toBack).RestoreCheckpoint();
        Assert.AreEqual(run.Motion, resumed.Motion);
        resumed.Step(new(FULL, false));
        Assert.IsGreaterThan(WALL, resumed.Motion.Feet.X);
        Assert.IsTrue(resumed.Motion.Grounded);

        static CrystalAdventureRun _DepthRun(SaveSlotFiles slot, PlanarTerrain terrain, PlanarCheckpoint checkpoint, PlanarPassage toPit, PlanarPassage toBack) =>
            new(START, TUNING, terrain, BODY, slot, GOAL with { Exit = _Bounds(GOAL_X, GOAL_X) }, [],
                damage: new([], FALL, FRAME_LIMIT), checkpoints: [checkpoint], checkpointLayout: STAGE, passages: [toPit, toBack]);
    }
}
