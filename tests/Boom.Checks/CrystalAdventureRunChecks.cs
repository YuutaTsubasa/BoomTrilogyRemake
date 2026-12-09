using System.Numerics;
using System.Text.Json;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CrystalAdventureRunChecks
{
    private const string CRYSTAL = "crystal", STAGE = "test-stage", STATE = "State", CLEARED = "Cleared";
    private const int FIRST = 0, SELECTED = 1, ONE_CLEAR = 1, RINGS = 4, TARGET_RINGS = 3, FRAME_LIMIT = 3;
    private const long NO_TICKS = 0, FIRST_TICK = 1;
    private const float ZERO = 0f, FULL = 1f, EDGE = 4f, EXIT_START = .2f, EXIT_END = .3f, WALL = .15f;
    private const float SPEED = 30f, ACCELERATION = 1800f, GRAVITY = 60f, TERMINAL = 8f, JUMP = 12f;
    private const float RADIUS = .025f, SNAP = .05f, WALKABLE = .5f;
    private static readonly PlanarBody BODY = new(RADIUS, FULL, SNAP, WALKABLE);
    private static readonly PlanarMotionTuning TUNING = new(SPEED, ACCELERATION, GRAVITY, TERMINAL, JUMP);
    private static readonly PlanarTerrainEdge FLOOR = new(new(-EDGE, ZERO), new(EDGE, ZERO), Vector2.UnitY);
    private static readonly PlanarMotion START = new(Vector2.Zero, Vector2.Zero, true);
    private static readonly AdventureClearGoal GOAL = new(STAGE, new(new(EXIT_START, -FULL), new(EXIT_END, FULL)), TARGET_RINGS, FRAME_LIMIT);
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void CrossingTheExitRecordsTheSelectedSlotAndStopsTheRun()
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL);
        run.Step(new(FULL, false), RINGS);
        Assert.IsGreaterThan(EXIT_END, run.Motion.Feet.X);
        Assert.AreEqual(new CrystalAdventureRecord(RINGS, FIRST_TICK, true, true), run.Clear);
        var firstWrite = File.ReadAllText(slot.Path);

        run.Step(new(-FULL, true), TARGET_RINGS);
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
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR, wall]), BODY, slot, GOAL);

        run.Step(new(FULL, false), RINGS);
        Assert.AreEqual(WALL - RADIUS, run.Motion.Feet.X);
        Assert.IsNull(run.Clear);
        Assert.IsFalse(slot.Occupied);
    }

    [TestMethod]
    public void FailureToSaveLeavesTheExitStepAvailableToRetry()
    {
        const string UNSUPPORTED = """{"Version":0,"State":{}}""", SUPPORTED = """{"Version":1,"State":{}}""";
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var run = new CrystalAdventureRun(START, TUNING, new([FLOOR]), BODY, slot, GOAL);
        var move = new PlanarMotionInput(FULL, false);
        File.WriteAllText(slot.Path, UNSUPPORTED);

        Assert.ThrowsExactly<InvalidDataException>(() => run.Step(move, RINGS));
        Assert.AreEqual(START, run.Motion);
        Assert.AreEqual(NO_TICKS, run.Ticks);
        Assert.IsNull(run.Clear);
        Assert.AreEqual(UNSUPPORTED, File.ReadAllText(slot.Path));

        File.WriteAllText(slot.Path, SUPPORTED);
        run.Step(move, RINGS);
        Assert.AreEqual(FIRST_TICK, run.Ticks);
        Assert.IsNotNull(run.Clear);
    }
}
