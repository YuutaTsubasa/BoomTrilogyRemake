using Boom.Remake.Engine;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class MenuLegendChecks
{
    [TestMethod]
    public void OccupiedSlotOffersContinueAndDeleteKeycaps()
    {
        const int GAME = 1, SLOT = 0, DELETE_HINT = 2;
        const string MOVE = "Left / Right", ENTER = "Enter", DELETE_KEY = "Y", ESCAPE = "Esc", TRIANGLE = "Triangle";
        const string CHOOSE = "Choose file", CONTINUE = "Continue", DELETE = "Delete", BACK = "Back", PLAY = "Play";
        var slots = new TrilogyMenu(GAME, [SLOT, SLOT, SLOT], MenuPage.Slots);
        MenuHint[] used = [new(MOVE, CHOOSE), new(ENTER, CONTINUE), new(DELETE_KEY, DELETE), new(ESCAPE, BACK)];
        MenuHint[] empty = [new(MOVE, CHOOSE), new(ENTER, PLAY), new(ESCAPE, BACK)];
        CollectionAssert.AreEqual(used, MenuControls.KEYBOARD.Legend(slots, true));
        CollectionAssert.AreEqual(empty, MenuControls.KEYBOARD.Legend(slots, false));
        Assert.AreEqual(new MenuHint(TRIANGLE, DELETE), MenuControls.PLAY_STATION.Legend(slots, true)[DELETE_HINT]);
    }
}
