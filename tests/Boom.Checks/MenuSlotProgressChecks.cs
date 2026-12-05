using System.Text.Json.Nodes;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class MenuSlotProgressChecks
{
    private static readonly string[] GAMES = ["lyric", "crystal", "fire-ice"];
    private const int FIRST = 0, EXISTING = 1, EMPTY = 2, PERCENT = 37;
    private const string FIRE_ICE = "fire-ice", CURRENT = "Current", STAGE = "Stage B", COUNTS = "FireIceCounts", CREDIT = "Percent";

    [TestMethod]
    public void CardsReadTheirOwnCheckpointAndEmptySlotsCanStart()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            Array.ForEach(GAMES, game =>
            {
                var slot = new SaveSlotFiles(folder.FullName, game, EXISTING);
                new SaveFile<JsonObject>(slot.Path).Write(new() { [CURRENT] = game + STAGE, [COUNTS] = new JsonObject { [CREDIT] = PERCENT } });
            });
            var slots = new MenuSaveSlots(folder.FullName, GAMES);
            Array.ForEach(Enumerable.Range(FIRST, GAMES.Length).ToArray(), game =>
            {
                var menu = new TrilogyMenu(game, [EXISTING, EXISTING, EXISTING], MenuPage.Slots);
                Assert.AreEqual(GAMES[game] + STAGE, slots.Progress[game][EXISTING]?.Level);
                Assert.AreEqual(GAMES[game] == FIRE_ICE ? PERCENT : (int?)null, slots.Progress[game][EXISTING]?.Percent);
                Assert.AreEqual(MenuPage.Play, slots.Apply(menu, MenuInput.Confirm, true).Page);
                var empty = slots.Apply(menu, MenuInput.Next, true);
                var prompt = slots.Apply(empty, MenuInput.Confirm, true);
                Assert.AreEqual(FileQuestion.StartNew, prompt.Question);
                var start = slots.Apply(slots.Apply(prompt, MenuInput.Next, true), MenuInput.Confirm, true);
                Assert.AreEqual(MenuPage.Play, start.Page);
                Assert.AreEqual(EMPTY, start.Slot);
                Assert.IsFalse(File.Exists(new SaveSlotFiles(folder.FullName, GAMES[game], EMPTY).Path));
            });
        }
        finally { folder.Delete(recursive: true); }
    }
}
