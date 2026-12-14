using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class CrystalAdventureRunChecks
{
    private static readonly Vector2 LAUNCH_VELOCITY = new(4f, 12f);

    [TestMethod]
    public void GuidedFlightHandlesNonzeroDisplacementWhoseLengthUnderflows()
    {
        const float BODY_OFFSET = .65f, TINY_RISE = 1e-24f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var destination = Vector2.UnitY * TINY_RISE;
        var route = new PlanarSpringPath([new(destination, ZERO, SPEED)], Vector2.UnitX);
        var spring = new PlanarFloorSpring(new(ZERO, BODY_OFFSET), ZERO, RADIUS, Vector2.UnitY, route);
        var run = new CrystalAdventureRun(START with { Depth = ZERO }, TUNING, new([FLOOR]), BODY, slot, GOAL, [], floorSprings: [spring]);

        run.Step(default);
        Assert.AreEqual(Vector2.Zero, run.Motion.Velocity);
        run.Step(default);
        Assert.AreEqual(destination, run.Motion.Feet);
        Assert.AreEqual(route.ExitVelocity, run.Motion.Velocity);
    }

    [TestMethod]
    public void InteractingWithAPassageInterruptsGuidedFlight()
    {
        const float BODY_OFFSET = .65f, ARRIVAL_X = 2f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var route = new PlanarSpringPath([new(Vector2.UnitY * EDGE, ZERO, SPEED)], Vector2.UnitX);
        var spring = new PlanarFloorSpring(new(ZERO, BODY_OFFSET), ZERO, RADIUS, Vector2.UnitY, route);
        var run = new CrystalAdventureRun(START with { Depth = ZERO }, TUNING, new([FLOOR]), BODY, slot, GOAL, [],
            passages: [new(_Bounds(ZERO, ZERO), Vector2.UnitX * ARRIVAL_X)], floorSprings: [spring]);

        run.Step(default);
        Assert.AreEqual(Vector2.UnitY * SPEED, run.Motion.Velocity);
        run.Step(default(PlanarMotionInput) with { InteractPressed = true });
        run.Step(default);
        Assert.AreEqual(Vector2.UnitX * ARRIVAL_X, run.Motion.Feet);
        Assert.AreEqual(Vector2.Zero, run.Motion.Velocity);
    }

    [TestMethod]
    public void GuidedFlightSnapsToEachDestinationAndAppliesTheTerminalImpulse()
    {
        const float BODY_OFFSET = .65f, FIRST_X = .4f, NEXT_Y = .75f;
        const float FAST = 60f, SLOW = 30f, FIRST_RISE = .5f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var turn = new Vector2(FIRST_X, ZERO);
        var end = new Vector2(FIRST_X, NEXT_Y);
        var route = new PlanarSpringPath([new(turn, ZERO, FAST), new(end, ZERO, SLOW)], Vector2.UnitX * FAST);
        var spring = new PlanarFloorSpring(new(ZERO, BODY_OFFSET), ZERO, RADIUS, Vector2.UnitY, route);
        var run = new CrystalAdventureRun(START with { Depth = ZERO }, TUNING, new([FLOOR]), BODY, slot,
            GOAL with { Exit = _Bounds(EDGE, EDGE) }, [], floorSprings: [spring]);

        run.Step(default);
        Assert.AreEqual(Vector2.UnitX * FAST, run.Motion.Velocity);
        var opposing = new PlanarMotionInput(-FULL, true, AttackPressed: true);
        run.Step(opposing);
        Assert.AreEqual(turn, run.Motion.Feet);
        Assert.AreEqual(Vector2.UnitY * SLOW, run.Motion.Velocity);
        run.Step(opposing);
        Assert.AreEqual(FIRST_RISE, run.Motion.Feet.Y);
        run.Step(opposing);
        Assert.AreEqual(end, run.Motion.Feet);
        Assert.AreEqual(route.ExitVelocity, run.Motion.Velocity);
        run.Step(default);
        Assert.IsGreaterThan(end.X, run.Motion.Feet.X);
        Assert.IsLessThan(end.Y, run.Motion.Feet.Y);
    }

    [TestMethod]
    public void RetryingACheckpointSaveAlsoRetriesItsFloorSpring()
    {
        const float BODY_OFFSET = .65f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var spring = new PlanarFloorSpring(new(ZERO, BODY_OFFSET), ZERO, FULL, Vector2.UnitY * JUMP);
        var run = new CrystalAdventureRun(START with { Depth = ZERO }, TUNING, new([FLOOR]), BODY, slot, GOAL, [],
            checkpoints: [new(_Bounds(ZERO, ZERO), Vector2.Zero)], checkpointLayout: STAGE, floorSprings: [spring]);
        File.WriteAllText(slot.Path, UNSUPPORTED);
        Assert.ThrowsExactly<InvalidDataException>(() => run.Step(default));
        Assert.AreEqual(NO_TICKS, run.Ticks);
        File.WriteAllText(slot.Path, SUPPORTED);
        run.Step(default);
        Assert.AreEqual(FIRST, run.ActiveCheckpoint);
        Assert.AreEqual(spring.Velocity, run.Motion.Velocity);
    }

    [TestMethod]
    public void ACardFloorSpringLaunchesOnlyOnItsPlaneAndRearmsAfterLeaving()
    {
        const float BODY_OFFSET = .65f, CONTACT_RADIUS = .12f, FAR_DEPTH = 10f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var spring = new PlanarFloorSpring(new(ZERO, BODY_OFFSET), ZERO, CONTACT_RADIUS, Vector2.UnitY * JUMP);
        const int LEFT = -1, UP = 1, SPENT = 1;
        var spent = new PlanarAirState(LEFT, UP, FULL, SPENT, SPENT, true);
        CrystalAdventureRun Start(float depth) => new(START with { Grounded = false, Depth = depth, Air = spent }, TUNING,
            new([FLOOR]), BODY, slot, GOAL, [], floorSprings: [spring]);

        var other = Start(FAR_DEPTH);
        other.Step(default);
        Assert.AreEqual(ZERO, other.Motion.Velocity.Y);

        var run = Start(ZERO);
        run.Step(default);
        Assert.AreEqual(JUMP, run.Motion.Velocity.Y);
        Assert.IsFalse(run.Motion.Air.DoubleJumped);
        Assert.AreEqual(FIRST, run.Motion.Air.VerticalUsed);
        run.Step(default);
        Assert.IsLessThan(JUMP, run.Motion.Velocity.Y);
        var relaunched = Enumerable.Range(FIRST, FixedStepClock.STEPS_PER_SECOND).Any(_ =>
        {
            run.Step(default);
            return run.Motion.Velocity.Y == JUMP;
        });
        Assert.IsTrue(relaunched);
    }

    [TestMethod]
    public void ACardFloorSpringFindsTheFirstSphereCrossedBetweenFrames()
    {
        const float CENTER_HEIGHT = .65f, SMALL_RADIUS = .03f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var spring = new PlanarFloorSpring(new(PICKUP_START, CENTER_HEIGHT), ZERO, SMALL_RADIUS, Vector2.UnitY * JUMP);
        var later = spring with { Center = new(AFTER_EXIT_START, CENTER_HEIGHT), Velocity = Vector2.UnitY };
        var run = new CrystalAdventureRun(START with { Depth = ZERO }, TUNING, new([FLOOR]), BODY, slot,
            GOAL with { Exit = _Bounds(EDGE, EDGE) }, [], floorSprings: [later, spring]);
        run.Step(new(FULL, false));
        Assert.IsGreaterThan(AFTER_EXIT_START, run.Motion.Feet.X);
        Assert.AreEqual(spring.Velocity, run.Motion.Velocity);
    }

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
        Assert.IsGreaterThan(PICKUP_START, run.Motion.Feet.X);
        Assert.AreEqual(LAUNCH_VELOCITY.X, run.Motion.Velocity.X);
        Assert.IsGreaterThan(ZERO, run.Motion.Feet.Y);
        Assert.IsLessThan(LAUNCH_VELOCITY.Y, run.Motion.Velocity.Y);
    }

    [TestMethod]
    public void ALaunchPadSharesItsExactContactPointWithPickups()
    {
        const float SPAWN_X = -.1f, CONTACT = .04f, PAD_END = .4f, MOVE_SPEED = 25f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var trigger = _Bounds(CONTACT, PAD_END);
        var run = new CrystalAdventureRun(START with { Feet = new(SPAWN_X, ZERO) }, TUNING with { Speed = MOVE_SPEED },
            new([FLOOR]), BODY, slot, GOAL, [trigger], launchPads: [new(trigger, LAUNCH_VELOCITY)]);

        run.Step(new(FULL, false));
        Assert.AreEqual(CONTACT, run.Motion.Feet.X);
        Assert.AreEqual(ONE_RING, run.Rings);
        run.Step(new(FULL, false));
        Assert.IsGreaterThan(ZERO, run.Motion.Feet.Y);
    }

    [TestMethod]
    public void APassageCanLandOnAnAirborneLaunchPad()
    {
        const float ARRIVAL_X = 2f, ARRIVAL_Y = .5f, GOAL_LEFT = 3f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var arrival = new Vector2(ARRIVAL_X, ARRIVAL_Y);
        var pad = new PlanarLaunchPad(new(arrival, arrival), LAUNCH_VELOCITY);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL with { Exit = _Bounds(GOAL_LEFT, EDGE) }, [],
            passages: [new(_Bounds(ZERO, ZERO), arrival)], launchPads: [new(EARLY, Vector2.UnitY), pad]);

        run.Step(default(PlanarMotionInput) with { InteractPressed = true });

        Assert.AreEqual(arrival, run.Motion.Feet);
        Assert.AreEqual(LAUNCH_VELOCITY, run.Motion.Velocity);
    }

    [TestMethod]
    public void AStageExitBeforeThePadStillClears()
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL, [],
            launchPads: [new(LATE, LAUNCH_VELOCITY)]);

        run.Step(new(FULL, false));

        Assert.IsNotNull(run.Clear);
        Assert.AreEqual(new Vector2(EXIT_START, ZERO), run.ExitContact);
        Assert.AreEqual(new Vector2(AFTER_EXIT_START, ZERO), run.Motion.Feet);
        Assert.IsTrue(slot.Occupied);
    }
}
