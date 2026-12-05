using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class TrilogyMenuChecks
{
    private const int LYRIC = 0, SHATTERED = 1, ICE = 2, FIRST_FILE = 0, SECOND_FILE = 1, LAST_FILE = 2;
    private const float FULL = 1f, HIDDEN = 0f, TOLERANCE = 0.00001f;

    [TestMethod]
    public void NavigatingAwayAndBackRestoresTheSameValue()
    {
        var files = new TrilogyMenu(SHATTERED, [FIRST_FILE, SECOND_FILE, LAST_FILE], MenuPage.Slots);
        var next = files.Apply(MenuInput.Next, true);
        var restored = next.Apply(MenuInput.Previous, true);
        var reloaded = new TrilogyMenu(files.Game, files.Slots.ToArray(), files.Page);
        Assert.AreNotEqual(files, next);
        Assert.AreNotEqual(files, files.Apply(MenuInput.Back, true));
        Assert.AreEqual(files, restored);
        Assert.AreEqual(files, reloaded);
        Assert.AreEqual(files.GetHashCode(), restored.GetHashCode());
        Assert.Contains(reloaded, new HashSet<TrilogyMenu> { files });
    }

    [TestMethod]
    public void ExpandsTheChosenTitleAndRemembersEachGamesSaveFileOnBack()
    {
        var start = new TrilogyMenu(LYRIC, [FIRST_FILE, SECOND_FILE, FIRST_FILE]);
        var focused = start.Apply(MenuInput.Previous, true);
        Assert.AreEqual(ICE, focused.Game);
        Assert.IsGreaterThan(focused.PanelShare(LYRIC), focused.PanelShare(ICE));
        Assert.AreEqual(FULL, Enumerable.Range(LYRIC, TrilogyMenu.GAMES).Sum(focused.PanelShare), TOLERANCE);
        var title = focused.Apply(MenuInput.Confirm, true);
        Assert.AreEqual(title, title.Apply(MenuInput.Next, true));
        Assert.AreEqual(FULL, title.PanelShare(ICE));
        Assert.AreEqual(HIDDEN, title.PanelShare(SHATTERED));
        var slots = title.Apply(MenuInput.Confirm, true).Apply(MenuInput.Previous, true);
        Assert.AreEqual(LAST_FILE, slots.Slot);
        Assert.AreEqual(FIRST_FILE, focused.Slot);
        var again = slots.Apply(MenuInput.Back, true).Apply(MenuInput.Back, true)
            .Apply(MenuInput.Previous, true).Apply(MenuInput.Confirm, true).Apply(MenuInput.Confirm, true);
        Assert.AreEqual(SECOND_FILE, again.Slot);
        Assert.AreEqual(LAST_FILE, again.Slots[ICE]);
        var launch = again.Apply(MenuInput.Confirm, true);
        Assert.AreEqual(MenuPage.Play, launch.Page);
        Assert.AreEqual(SHATTERED, launch.Game);
        Assert.AreEqual(launch, launch.Apply(MenuInput.Next, true));
    }

    [TestMethod]
    public void MissingTitleStaysOnTheCurrentPageAndClosingNeverLaunches()
    {
        var library = new TrilogyMenu(LYRIC, [FIRST_FILE, FIRST_FILE, FIRST_FILE]);
        Assert.AreEqual(library, library.Apply(MenuInput.Confirm, false));
        Assert.AreEqual(MenuPage.Closed, library.Apply(MenuInput.Back, false).Page);
        var title = library.Apply(MenuInput.Confirm, true);
        Assert.AreEqual(MenuPage.Closed, title.Apply(MenuInput.Close, false).Page);
        var files = title.Apply(MenuInput.Confirm, true);
        Assert.AreEqual(files, files.Apply(MenuInput.Confirm, false));
        Assert.AreEqual(MenuPage.Closed, files.Apply(MenuInput.Close, false).Page);
    }
}
