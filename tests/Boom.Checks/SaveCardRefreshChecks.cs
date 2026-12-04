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

    private MenuSaveSlots _Menu() => new(_root.FullName, GAMES, slot =>
        new SaveFile<string>(slot.Path).Read() is {} label ? new(null, label) : null);

    private SaveFile<string> _Save(int slot) => new(new SaveSlotFiles(_root.FullName, GAMES[FIRST], slot).Path);

    private static TrilogyMenu _At(MenuPage page) => new(FIRST, [FIRST, FIRST, FIRST], page);
}
