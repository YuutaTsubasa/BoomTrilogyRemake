using System.Text.Json;
using Boom.Checks;
using Boom.Remake.Assets;
using Boom.Remake.Engine;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class BundledGoalChecks
{
    private const int FIRST = 0, PAIRED = 20, SOLO = 28, FINISHED = 12, TICK = 1, INITIAL_HAMMERS = 10;
    private const string PAIR = "Pair", SINGLE = "Single", UNKNOWN = "Missing", FRONT = "/ZoneA", BACK = "/ZoneB";
    private const string TARGETS = "fi.campaign.targets.json", TREASURES = "fi.campaign.treasures.json", EMPTY = "{}";
    private const string TOOL = "Boom.AssetLinks.dll", PACK = "pack-local", RECIPES = "goals", BUNDLE = "goals.assets.zip", GAME = "fire-ice";
    private static readonly string[] BONUS = ["Thunder07/ZoneA", "Thunder08/ZoneA", "Thunder09/ZoneA",
        "Thunder10/ZoneA", "Thunder11/ZoneA", "Thunder12/ZoneA"];
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _folder.Delete(recursive: true);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void SaveCardDistinguishesZeroTargetsFromMissingLevels(bool listed)
    {
        var solo = Enumerable.Range(FIRST, SOLO).Select(i => SINGLE + i + FRONT);
        var paired = Enumerable.Range(FIRST, PAIRED).SelectMany(i => new[] { PAIR + i + FRONT, PAIR + i + BACK });
        var targets = solo.Concat(paired).Concat(BONUS).ToDictionary(key => key, _ => new { rings = FIRST, seconds = FIRST });
        File.WriteAllText(Path.Combine(_folder.FullName, TARGETS), JsonSerializer.Serialize(targets));
        File.WriteAllText(Path.Combine(_folder.FullName, TREASURES), EMPTY);
        var bundle = Path.Combine(_folder.FullName, BUNDLE);
        CheckProcess.Dotnet(_folder.FullName, Path.Combine(AppContext.BaseDirectory, TOOL), PACK,
            Path.Combine(AppContext.BaseDirectory, RECIPES), _folder.FullName, bundle).ExpectExit(FIRST);

        var cleared = listed ? solo.Take(FINISHED).ToArray() : Enumerable.Range(FIRST, FINISHED).Select(i => UNKNOWN + i).ToArray();
        var records = cleared.ToDictionary(key => key, _ => FireIceStageResult.Finish(null, FIRST, TICK, null));
        using var journal = JsonSerializer.SerializeToDocument(new { Cleared = cleared, FireIceRecords = records, FireIceMechs = Array.Empty<string>() });
        var slot = new SaveSlotFiles(_folder.FullName, GAME, FIRST);
        new SaveFile<JsonDocument>(slot.Path).Write(journal);

        using var reader = new LocalBundleReader(bundle);
        var card = new BundledSaveProgress(reader).Read(slot);
        var low = new FireIceCompletion(FIRST, FINISHED, FIRST, INITIAL_HAMMERS, FIRST, FIRST);
        var high = low with { PerfectLevels = FINISHED };
        Assert.AreEqual(listed ? high.Percent : low.Percent, card?.Percent);
        Assert.AreEqual(listed ? (int?)null : high.Percent, card?.MaximumPercent);
    }
}
