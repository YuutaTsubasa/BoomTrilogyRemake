using System.Numerics;
using System.Text.Json;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class CrystalAdventureRunChecks
{
    private const string TREASURES = "Treasures", CHEST = "preview-chest", AFTER_EXIT = "after-exit";

    [TestMethod]
    public void AStageRecordsTreasuresThroughTheExitWithoutAddingRings()
    {
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);

        var run = Run();
        run.Step(new(FULL, false));
        Assert.IsTrue(run.CollectedTreasure(FIRST));
        Assert.AreEqual(FIRST, run.Rings);
        Assert.IsFalse(run.Clear?.RingToken ?? true);

        Run().Step(new(FULL, false));
        using var save = JsonDocument.Parse(File.ReadAllText(slot.Path));
        var items = save.RootElement.GetProperty(STATE).GetProperty(TREASURES).GetProperty(STAGE);
        Assert.AreEqual(ONE_CLEAR, items.GetArrayLength());
        Assert.AreEqual(CHEST, items[FIRST].GetString());

        CrystalAdventureRun Run() => new(START, TUNING, new([FLOOR]), BODY, slot, GOAL, [],
            treasures: [new(CHEST, EARLY), new(AFTER_EXIT, LATE)]);
    }

    [TestMethod]
    public void ACheckpointRetainsItsCollectedTreasuresWithoutClaimingTheClear()
    {
        const string LAYOUT = "test-layout";
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var run = Run();
        run.Step(default);
        Assert.IsNull(run.Clear);
        using var checkpoint = JsonDocument.Parse(File.ReadAllText(slot.Path));
        Assert.IsFalse(checkpoint.RootElement.GetProperty(STATE).TryGetProperty(TREASURES, out _));

        var resumed = Run().RestoreCheckpoint();
        Assert.IsTrue(resumed.CollectedTreasure(FIRST));
        resumed.Step(new(FULL, false));
        using var completed = JsonDocument.Parse(File.ReadAllText(slot.Path));
        Assert.AreEqual(CHEST, completed.RootElement.GetProperty(STATE).GetProperty(TREASURES).GetProperty(STAGE)[FIRST].GetString());

        CrystalAdventureRun Run() => new(START, TUNING, new([FLOOR]), BODY, slot, GOAL, [],
            checkpoints: [new(_Bounds(ZERO, ZERO), Vector2.Zero)], checkpointLayout: LAYOUT,
            treasures: [new(CHEST, _Bounds(ZERO, ZERO))]);
    }
}
