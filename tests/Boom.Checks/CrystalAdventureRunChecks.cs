using System.Numerics;
using System.Text.Json;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed partial class CrystalAdventureRunChecks
{
    private const string UNSUPPORTED = """{"Version":0,"State":{}}""", SUPPORTED = """{"Version":1,"State":{}}""";
    private const string CRYSTAL = "crystal", STAGE = "test-stage", STATE = "State", CLEARED = "Cleared";
    private const string FLYER = "Flyer", RUNNER = "Runner";
    private const int FIRST = 0, SELECTED = 1, ONE_CLEAR = 1, ONE_RING = 1, FRAME_LIMIT = 3;
    private const long NO_TICKS = 0, FIRST_TICK = 1;
    private const float ZERO = 0f, FULL = 1f, EDGE = 4f, EXIT_START = .2f, EXIT_END = .3f, WALL = .15f;
    private const float PICKUP_START = .05f, PICKUP_END = .08f, AFTER_EXIT_START = .4f, AFTER_EXIT_END = .45f;
    private const float SPEED = 30f, ACCELERATION = 1800f, GRAVITY = 60f, TERMINAL = 8f, JUMP = 12f;
    private const float RADIUS = .025f, SNAP = .05f, WALKABLE = .5f;
    private static readonly PlanarBody BODY = new(RADIUS, FULL, SNAP, WALKABLE);
    private static readonly PlanarMotionTuning TUNING = new(SPEED, ACCELERATION, GRAVITY, TERMINAL, JUMP);
    private static readonly PlanarTerrainEdge FLOOR = new(new(-EDGE, ZERO), new(EDGE, ZERO), Vector2.UnitY);
    private static readonly PlanarMotion START = new(Vector2.Zero, Vector2.Zero, true);
    private static readonly AdventureClearGoal GOAL = new(STAGE, _Bounds(EXIT_START, EXIT_END), ONE_RING, FRAME_LIMIT);
    private static readonly PlanarTriggerBounds EARLY = _Bounds(PICKUP_START, PICKUP_END), LATE = _Bounds(AFTER_EXIT_START, AFTER_EXIT_END);
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void CrossingTheExitRecordsTheSelectedSlotAndStopsTheRun()
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL, [LATE, EARLY]);
        run.Step(new(FULL, false));
        Assert.IsGreaterThan(EXIT_END, run.Motion.Feet.X);
        Assert.AreEqual(ONE_RING, run.Rings);
        Assert.AreEqual(new CrystalAdventureRecord(ONE_RING, FIRST_TICK, true, true), run.Clear);
        var firstWrite = File.ReadAllText(slot.Path);

        run.Step(new(-FULL, true));
        Assert.AreEqual(FIRST_TICK, run.Ticks);
        Assert.AreEqual(firstWrite, File.ReadAllText(slot.Path));
        Assert.IsFalse(new SaveSlotFiles(_directory.FullName, CRYSTAL, FIRST).Occupied);
        using var save = JsonDocument.Parse(firstWrite);
        var cleared = save.RootElement.GetProperty(STATE).GetProperty(CLEARED);
        Assert.AreEqual(ONE_CLEAR, cleared.GetArrayLength());
        Assert.AreEqual(STAGE, cleared[FIRST].GetString());
    }

    [TestMethod]
    public void AWallBeforeTheExitPreventsTheClear()
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var wall = new PlanarTerrainEdge(new(WALL, ZERO), new(WALL, EDGE), -Vector2.UnitX);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR, wall]), BODY, slot, GOAL, [LATE, EARLY]);

        run.Step(new(FULL, false));
        Assert.AreEqual(WALL - RADIUS, run.Motion.Feet.X);
        Assert.AreEqual(ONE_RING, run.Rings);
        run.Step(new(-FULL, false));
        Assert.AreEqual(ONE_RING, run.Rings);
        Assert.IsNull(run.Clear);
        Assert.IsFalse(slot.Occupied);
    }

    [TestMethod]
    public void FailureToSaveLeavesTheExitStepAvailableToRetry()
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL, [EARLY]);
        var move = new PlanarMotionInput(FULL, false);
        File.WriteAllText(slot.Path, UNSUPPORTED);

        Assert.ThrowsExactly<InvalidDataException>(() => run.Step(move));
        Assert.AreEqual(START, run.Motion);
        Assert.AreEqual(NO_TICKS, run.Ticks);
        Assert.AreEqual(FIRST, run.Rings);
        Assert.IsNull(run.Clear);
        Assert.AreEqual(UNSUPPORTED, File.ReadAllText(slot.Path));

        File.WriteAllText(slot.Path, SUPPORTED);
        run.Step(move);
        Assert.AreEqual(FIRST_TICK, run.Ticks);
        Assert.AreEqual(ONE_RING, run.Rings);
        Assert.IsNotNull(run.Clear);
    }

    [TestMethod]
    public void AVerticalPickupJustPastAnExitDoesNotEarnCredit()
    {
        const float EXIT_Y = .05f, LATER_Y = .050000004f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var goal = GOAL with { Exit = new(new(-FULL, EXIT_Y), new(FULL, EXIT_Y)) };
        var after = new PlanarTriggerBounds(new(-FULL, LATER_Y), new(FULL, LATER_Y));
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, goal, [after]);

        run.Step(new(ZERO, true));
        Assert.AreEqual(FIRST, run.Rings);
        Assert.AreEqual(new CrystalAdventureRecord(FIRST, FIRST_TICK, false, true), run.Clear);
    }

    [TestMethod]
    public void AContactBeforeTheExitSpendsRingsAndProtectsTheNextStep()
    {
        const float HAZARD_START = .15f, HAZARD_END = .18f, FALL = -3f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var rules = new PlanarDamageRules([_Bounds(HAZARD_START, HAZARD_END)], FALL, FRAME_LIMIT);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL, [EARLY], rules);
        var move = new PlanarMotionInput(FULL, false);

        run.Step(move);
        Assert.IsTrue(run.Protected);
        Assert.AreEqual(FIRST, run.Rings);
        Assert.IsTrue(run.CollectedPickup(FIRST));
        Assert.AreEqual(HAZARD_START - BODY.Radius, run.Motion.Feet.X);
        Assert.IsFalse(slot.Occupied);

        run.Step(move);
        Assert.AreEqual(FIRST, run.Rings);
        Assert.IsTrue(slot.Occupied);
        Assert.IsFalse(run.Clear?.RingToken ?? true);
    }

    [TestMethod]
    public void AContactWithoutRingsRespawnsWithoutClearing()
    {
        const float HAZARD_START = .15f, HAZARD_END = .18f, FALL = -3f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var rules = new PlanarDamageRules([_Bounds(HAZARD_START, HAZARD_END)], FALL, FRAME_LIMIT);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL, [], rules);

        run.Step(new(FULL, false));
        Assert.AreEqual(START, run.Motion);
        Assert.IsTrue(run.Protected);
        Assert.IsFalse(slot.Occupied);
    }

    [TestMethod]
    public void AnImpactPastALedgeDoesNotEnableAGroundedJump()
    {
        const float LEDGE_END = .05f, HAZARD_START = .15f, HAZARD_END = .18f, FALL = -3f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var rules = new PlanarDamageRules([_Bounds(HAZARD_START, HAZARD_END)], FALL, FRAME_LIMIT);
        var ledge = new PlanarTerrainEdge(new(-EDGE, ZERO), new(LEDGE_END, ZERO), Vector2.UnitY);
        var run = new CrystalAdventureRun(START, TUNING, new([ledge]), BODY, slot, GOAL, [EARLY], rules);

        run.Step(new(FULL, false));
        Assert.IsFalse(run.Motion.Grounded);
        Assert.AreEqual(HAZARD_START - BODY.Radius, run.Motion.Feet.X);

        run.Step(new(ZERO, true));
        Assert.IsLessThan(ZERO, run.Motion.Feet.Y);
        Assert.IsFalse(run.Motion.Grounded);
    }

    [TestMethod]
    public void FallingBelowTheLimitRespawnsWithoutClearing()
    {
        const float FALL = -.01f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var rules = new PlanarDamageRules([], FALL, FRAME_LIMIT);
        var run = new CrystalAdventureRun(START, TUNING, new([]), BODY, slot, GOAL, [], rules);

        run.Step(default);
        Assert.AreEqual(START, run.Motion);
        Assert.IsTrue(run.Protected);
        Assert.IsFalse(slot.Occupied);
    }

    [TestMethod]
    public void RespawnUsesTheLatestCheckpointBeforeTheHazard()
    {
        const int SECOND_CHECKPOINT = 1;
        const float HAZARD_START = .31f, HAZARD_END = .32f, FALL = -3f;
        const float SECOND_SPAWN = .12f, OUTSIDE_START = .36f, OUTSIDE_END = .38f, FAR_EXIT = 3f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var rules = new PlanarDamageRules([_Bounds(HAZARD_START, HAZARD_END)], FALL, FRAME_LIMIT);
        var goal = GOAL with { Exit = _Bounds(FAR_EXIT, EDGE) };
        var checkpoint = new PlanarCheckpoint(_Bounds(EXIT_START, EXIT_END), new(SECOND_SPAWN, ZERO));
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, goal, [], rules,
            [new(EARLY, Vector2.Zero), checkpoint, new(_Bounds(OUTSIDE_START, OUTSIDE_END), new(EDGE, ZERO))]);

        run.Step(new(FULL, false));
        Assert.AreEqual(SECOND_CHECKPOINT, run.ActiveCheckpoint);
        Assert.AreEqual(checkpoint.Spawn, run.Motion.Feet);
        Assert.AreEqual(Vector2.Zero, run.Motion.Velocity);
        Assert.IsFalse(slot.Occupied);

        run.Step(new(-FULL, true));
        Assert.IsGreaterThan(ZERO, run.Motion.Feet.Y);
        Assert.AreEqual(SECOND_CHECKPOINT, run.ActiveCheckpoint);
    }

    [TestMethod]
    public void AReopenedSlotRestoresCheckpointTimeAndPickupsUntilAClear()
    {
        const string LAYOUT = "layout-fingerprint", UPDATED_LAYOUT = "different-fingerprint";
        const float CHECKPOINT_SPAWN = .32f, GOAL_LEFT = .7f, GOAL_RIGHT = .8f, LAST_PICKUP = .65f;
        const int RESTORED = 0, NO_CHECKPOINT = -1, TWO_RINGS = 2, ALTERNATE = 1;
        const long SECOND_TICK = 2;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var goal = GOAL with { Exit = _Bounds(GOAL_LEFT, GOAL_RIGHT) };
        var checkpoint = new PlanarCheckpoint(_Bounds(EXIT_START, EXIT_END), new(CHECKPOINT_SPAWN, ZERO));
        var move = new PlanarMotionInput(FULL, false);
        Run(LAYOUT).Step(move with { SwitchPressed = true });

        var resumed = Run(LAYOUT);
        Assert.AreEqual(RESTORED, resumed.ActiveCheckpoint);
        Assert.AreEqual(ALTERNATE, resumed.ActorIndex);
        Assert.AreEqual(FIRST_TICK, resumed.Ticks);
        Assert.AreEqual(ONE_RING, resumed.Rings);
        Assert.IsTrue(resumed.CollectedPickup(FIRST));
        Assert.AreEqual(checkpoint.Spawn, resumed.Motion.Feet);
        Assert.AreEqual(NO_CHECKPOINT, Run(UPDATED_LAYOUT).ActiveCheckpoint);

        resumed.Step(move);
        Assert.AreEqual(new CrystalAdventureRecord(TWO_RINGS, SECOND_TICK, true, true), resumed.Clear);
        Assert.AreEqual(NO_CHECKPOINT, Run(LAYOUT).ActiveCheckpoint);
        Assert.IsFalse(new SaveSlotFiles(_directory.FullName, CRYSTAL, FIRST).Occupied);

        CrystalAdventureRun Run(string layout) => new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, goal,
            [EARLY, _Bounds(LAST_PICKUP, GOAL_LEFT)], checkpoints: [checkpoint], checkpointLayout: layout,
                actors: [new(FLYER, TUNING), new(RUNNER, TUNING)]).RestoreCheckpoint();
    }

    [TestMethod]
    [DataRow("""{"Layout":"layout","Ticks":3,"Rings":1,"Collected":[0]}""")]
    [DataRow("""{"Layout":"layout","Index":0,"Ticks":3,"Collected":[0]}""")]
    public void AnIncompleteSnapshotDoesNotInventDefaultValues(string snapshot)
    {
        const string LAYOUT = "layout";
        const int NO_CHECKPOINT = -1;
        const string TEMPLATE = """{"Version":1,"State":{"PlanarCheckpoints":{"test-stage":PAYLOAD}}}""", PAYLOAD = "PAYLOAD";
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var incomplete = TEMPLATE.Replace(PAYLOAD, snapshot, StringComparison.Ordinal);
        File.WriteAllText(slot.Path, incomplete);
        var checkpoint = new PlanarCheckpoint(EARLY, Vector2.UnitX);

        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL, [EARLY],
            checkpoints: [checkpoint], checkpointLayout: LAYOUT).RestoreCheckpoint();

        Assert.AreEqual(NO_CHECKPOINT, run.ActiveCheckpoint);
        Assert.AreEqual(START, run.Motion);
        Assert.AreEqual(incomplete, File.ReadAllText(slot.Path));
    }

    [TestMethod]
    public void FailedCheckpointPublicationDoesNotAdvanceTheRun()
    {
        const string LAYOUT = "layout";
        const long NO_TICKS = 0;
        const string INVALID = """{"Version":1,"State":{"PlanarCheckpoints":[]}}""";
        const float GOAL_LEFT = .7f, GOAL_RIGHT = .8f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        File.WriteAllText(slot.Path, INVALID);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL with { Exit = _Bounds(GOAL_LEFT, GOAL_RIGHT) },
            [EARLY], checkpoints: [new(EARLY, Vector2.UnitX)], checkpointLayout: LAYOUT).RestoreCheckpoint();

        Assert.ThrowsExactly<InvalidDataException>(() => run.Step(new(FULL, false)));
        Assert.AreEqual(NO_TICKS, run.Ticks);
        Assert.AreEqual(FIRST, run.Rings);
        Assert.AreEqual(START, run.Motion);
        Assert.AreEqual(INVALID, File.ReadAllText(slot.Path));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void HomingHitsTheNearestTargetAndDropsTheChaseVelocity(bool nativeAirActions)
    {
        const float AIR = 1f, RANGE = 5f, CHASE_SPEED = 60f, REBOUND = 8f, FAR = 2f, FAR_END = 3f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var initial = new PlanarMotion(Vector2.UnitY * AIR, Vector2.Zero, false);
        var rules = new PlanarHomingRules(RANGE, CHASE_SPEED, REBOUND, FRAME_LIMIT, [_Bounds(FAR, FAR_END), _Bounds(EXIT_START, EXIT_END)]);
        var distantExit = GOAL with { Exit = _Bounds(FAR_END, EDGE) };
        var movement = nativeAirActions ? TUNING with { AirActions = new(REBOUND, CHASE_SPEED, AIR, FRAME_LIMIT, CHASE_SPEED, -CHASE_SPEED, AIR, FRAME_LIMIT, REBOUND) } : TUNING;
        var run = new CrystalAdventureRun(initial, movement, new([FLOOR]), BODY, slot, distantExit, [], homing: rules);

        run.Step(new(ZERO, JumpPressed: nativeAirActions, AttackPressed: !nativeAirActions));
        Assert.AreEqual(EXIT_START, run.Motion.Feet.X);
        Assert.AreEqual(new Vector2(ZERO, REBOUND), run.Motion.Velocity);
        Assert.IsNull(run.HomingTarget);

        run.Step(default);
        Assert.AreEqual(EXIT_START, run.Motion.Feet.X);
        Assert.IsGreaterThan(AIR, run.Motion.Feet.Y);
        Assert.IsFalse(slot.Occupied);
    }

    [TestMethod]
    public void HomingCannotCrossATerrainWall()
    {
        const float RANGE = 5f, CHASE_SPEED = 60f, REBOUND = 8f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var initial = new PlanarMotion(Vector2.UnitY, Vector2.Zero, false);
        var wall = new PlanarTerrainEdge(new(WALL, ZERO), new(WALL, EDGE), -Vector2.UnitX);
        var rules = new PlanarHomingRules(RANGE, CHASE_SPEED, REBOUND, FRAME_LIMIT, [_Bounds(EXIT_START, EXIT_END)]);
        var run = new CrystalAdventureRun(initial, TUNING, new([FLOOR, wall]), BODY, slot, GOAL, [], homing: rules);

        run.Step(new(ZERO, false, AttackPressed: true));
        Assert.AreEqual(WALL - RADIUS, run.Motion.Feet.X);
        Assert.AreEqual(Vector2.Zero, run.Motion.Velocity);
        Assert.IsNull(run.HomingTarget);
        Assert.IsFalse(slot.Occupied);
    }

    [TestMethod]
    public void HomingDoesNotLaunchFromASupportedFreshSpawn()
    {
        const float RANGE = 5f, CHASE_SPEED = 60f, REBOUND = 8f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var freshSpawn = START with { Grounded = false };
        var target = new PlanarTriggerBounds(new(EXIT_START, FULL), new(EXIT_END, EDGE));
        var rules = new PlanarHomingRules(RANGE, CHASE_SPEED, REBOUND, FRAME_LIMIT, [target]);
        var run = new CrystalAdventureRun(freshSpawn, TUNING, new([FLOOR]), BODY, slot, GOAL, [], homing: rules);

        run.Step(new(ZERO, false, AttackPressed: true));
        Assert.AreEqual(START, run.Motion);
        Assert.IsNull(run.HomingTarget);
    }

    [TestMethod]
    public void SwitchingActorsUsesTheNewMovementAndHomingPermissionsOnTheSameStep()
    {
        const float RANGE = 5f, CHASE_SPEED = 60f, REBOUND = 8f, TARGET_X = 4f, ALTERNATE_ACCELERATION = 60f;
        const int ALTERNATE = 1;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var initial = new PlanarMotion(Vector2.UnitY, Vector2.Zero, false);
        var target = new PlanarTriggerBounds(new(TARGET_X, ZERO), new(TARGET_X, EDGE));
        var rules = new PlanarHomingRules(RANGE, CHASE_SPEED, REBOUND, FRAME_LIMIT, [target]);
        var alternate = new PlanarActor(RUNNER, TUNING with { Acceleration = ALTERNATE_ACCELERATION }, CanHome: false);
        var run = new CrystalAdventureRun(initial, TUNING, new([FLOOR]), BODY, slot, GOAL with { Exit = _Bounds(TARGET_X, TARGET_X) }, [], homing: rules,
            actors: [new(FLYER, TUNING), alternate]);

        run.Step(new(FULL, false, AttackPressed: true, SwitchPressed: true));
        Assert.AreEqual(ALTERNATE, run.ActorIndex);
        Assert.AreEqual(alternate.Name, run.ActorName);
        Assert.AreEqual(FULL, run.Motion.Velocity.X);
        Assert.IsNull(run.HomingTarget);

        run.Step(new(ZERO, false, AttackPressed: true, SwitchPressed: true));
        Assert.AreEqual(FIRST, run.ActorIndex);
        Assert.AreEqual(FIRST, run.HomingTarget);
    }

    [TestMethod]
    [DataRow(ZERO, true)]
    [DataRow(FULL, false)]
    public void APassageChecksItsDestinationWithoutSweepingTheGap(float height, bool supported)
    {
        const float ARRIVAL = 2f, ARRIVAL_END = 3f;
        const int NO_CHECKPOINT = -1, LANDING_PICKUP = 1;
        var landing = _Bounds(ARRIVAL, ARRIVAL_END);
        var link = new PlanarPassage(_Bounds(ZERO, PICKUP_START), new(ARRIVAL, height));
        var between = new PlanarCheckpoint(EARLY, new(PICKUP_START, ZERO));
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL,
            [EARLY, landing], checkpoints: [between], passages: [link]);

        run.Step(default);
        Assert.AreEqual(START, run.Motion);
        run.Step(new(FULL, true, InteractPressed: true));

        Assert.AreEqual(link.Destination, run.Motion.Feet);
        Assert.AreEqual(Vector2.Zero, run.Motion.Velocity);
        Assert.AreEqual(supported, run.Motion.Grounded);
        Assert.IsNull(run.Clear);
        Assert.AreEqual(NO_CHECKPOINT, run.ActiveCheckpoint);
        Assert.IsFalse(run.CollectedPickup(FIRST));
        Assert.IsTrue(run.CollectedPickup(LANDING_PICKUP));
        Assert.IsFalse(slot.Occupied);

        run.Step(new(ZERO, true));
        Assert.AreEqual(supported, run.Motion.Feet.Y > height);
    }

    [TestMethod]
    public void APassageCanReachTheExitAndSaveTheSelectedSlot()
    {
        const float ARRIVAL = 2f, ARRIVAL_END = 3f;
        var landing = _Bounds(ARRIVAL, ARRIVAL_END);
        var link = new PlanarPassage(_Bounds(ZERO, PICKUP_START), new(ARRIVAL, ZERO));
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL with { Exit = landing }, [landing],
            passages: [link]);

        run.Step(new(ZERO, false, InteractPressed: true));

        Assert.AreEqual(new CrystalAdventureRecord(ONE_RING, FIRST_TICK, true, true), run.Clear);
        Assert.IsTrue(slot.Occupied);
        Assert.IsFalse(new SaveSlotFiles(_directory.FullName, CRYSTAL, FIRST).Occupied);
    }

    private static PlanarTriggerBounds _Bounds(float low, float high) => new(new(low, -FULL), new(high, FULL));
}
