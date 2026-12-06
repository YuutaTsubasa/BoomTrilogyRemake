using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class SaveCardRefreshChecks
{
    private const int FIRST = 0, SECOND = 1;
    private const string BEFORE = "First area", AFTER = "Next area";
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory();
    private static readonly string[] GAMES = ["lyric", "crystal", "fire-ice"];

    [TestCleanup]
    public void Cleanup() => _root.Delete(recursive: true);

    [TestMethod]
    public void EntryAndFocusReadTheLatestProgress()
    {
        var files = _Menu();
        var selected = _Save(SECOND);
        selected.Write(BEFORE);
        var menu = files.Apply(_At(MenuPage.Title), MenuInput.Confirm, true);
        Assert.IsTrue(files.Occupied[FIRST][SECOND]);
        Assert.AreEqual(BEFORE, files.Progress[FIRST][SECOND]?.Label);
        selected.Write(AFTER);
        menu = files.Apply(menu, MenuInput.Next, true);
        Assert.AreEqual(SECOND, menu.Slot);
        Assert.AreEqual(AFTER, files.Progress[FIRST][SECOND]?.Label);
    }

    [TestMethod]
    public void ConfirmingAnEmptyCardThatBecameOccupiedRequiresAnotherSelection()
    {
        var files = _Menu();
        _Save(FIRST).Write(AFTER);
        var menu = files.Apply(_At(MenuPage.Slots), MenuInput.Confirm, true);
        Assert.AreEqual(MenuPage.Slots, menu.Page);
        Assert.AreEqual(FileQuestion.None, menu.Question);
        Assert.IsNotNull(files.Message);
        Assert.AreEqual(AFTER, files.Progress[FIRST][FIRST]?.Label);
        Assert.AreEqual(MenuPage.Play, files.Apply(menu, MenuInput.Confirm, true).Page);
    }

    [TestMethod]
    public void DeletingAChangedCardDisplaysItsNewProgressFirst()
    {
        var selected = _Save(FIRST);
        selected.Write(BEFORE);
        var files = _Menu();
        selected.Write(AFTER);
        var menu = files.Apply(_At(MenuPage.Slots), MenuInput.Delete, true);
        Assert.AreEqual(FileQuestion.None, menu.Question);
        Assert.IsNotNull(files.Message);
        Assert.AreEqual(AFTER, selected.Read());
        Assert.AreEqual(AFTER, files.Progress[FIRST][FIRST]?.Label);
        Assert.AreEqual(FileQuestion.Delete, files.Apply(menu, MenuInput.Delete, true).Question);
    }

    [TestMethod]
    [DataRow("lyric")]
    [DataRow("crystal")]
    [DataRow("fire-ice")]
    public void DeleteKeepsAReplacementWithTheSameVisibleProgress(string gameKey)
    {
        const string LEVEL = "Current", CHECKPOINT = "Checkpoint", ARCHIVES = "*.removed-*.json";
        var selected = new SaveSlotFiles(_root.FullName, gameKey, FIRST);
        var save = new SaveFile<Dictionary<string, string>>(selected.Path);
        save.Write(new() { [LEVEL] = BEFORE, [CHECKPOINT] = BEFORE });
        var replace = false;
        var files = new MenuSaveSlots(_root.FullName, GAMES, ReadProgress);
        var menu = new TrilogyMenu(Array.IndexOf(GAMES, gameKey), [FIRST, FIRST, FIRST], MenuPage.Slots);

        replace = true;
        menu = Delete(menu);
        Assert.AreEqual(AFTER, save.Read()?[CHECKPOINT]);
        Assert.IsNotNull(files.Message);
        Assert.IsEmpty(_root.GetFiles(ARCHIVES));

        Delete(menu);
        Assert.IsNull(save.Read());
        Assert.IsNull(files.Message);
        var archived = new SaveFile<Dictionary<string, string>>(_root.GetFiles(ARCHIVES).Single().FullName);
        Assert.AreEqual(AFTER, archived.Read()?[CHECKPOINT]);

        SaveCardProgress? ReadProgress(SaveSlotFiles slot)
        {
            var progress = SaveCardProgress.Read(slot);
            if (replace && slot.Path == selected.Path)
            {
                replace = false;
                save.Write(new() { [LEVEL] = BEFORE, [CHECKPOINT] = AFTER });
            }

            return progress;
        }

        TrilogyMenu Delete(TrilogyMenu slots)
        {
            var first = files.Apply(slots, MenuInput.Delete, true);
            Assert.AreEqual(FileQuestion.Delete, first.Question);
            var second = Yes(first);
            Assert.AreEqual(FileQuestion.ConfirmDeletion, second.Question);
            return Yes(second);
        }

        TrilogyMenu Yes(TrilogyMenu prompt) => files.Apply(files.Apply(prompt, MenuInput.Next, true), MenuInput.Confirm, true);
    }

    private MenuSaveSlots _Menu() => new(_root.FullName, GAMES, slot =>
        new SaveFile<string>(slot.Path).Read() is {} label ? new SaveCardProgress(label, null, ShowLocation: false) : null);

    private SaveFile<string> _Save(int slot) => new(new SaveSlotFiles(_root.FullName, GAMES[FIRST], slot).Path);

    private static TrilogyMenu _At(MenuPage page) => new(FIRST, [FIRST, FIRST, FIRST], page);
}
