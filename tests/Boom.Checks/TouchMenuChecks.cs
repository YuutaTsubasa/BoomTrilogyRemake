using Boom.Remake.Engine;
using Boom.Remake.Engine.Touch;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class TouchMenuChecks
{
    private const long FIRST_FINGER = 1, SECOND_FINGER = 2;
    private const float ZERO = 0f, CARD_TOP = 0.2f, CARD_WIDTH = 0.25f, CARD_HEIGHT = 0.5f;
    private const float FIRST_LEFT = 0.1f, SECOND_LEFT = 0.5f;
    private const float FIRST_X = 0.2f, SECOND_X = 0.6f, MID_Y = 0.45f, OUTSIDE_X = 0.9f, OUTSIDE_Y = 0.9f;

    [TestMethod]
    public void TapInsideAZoneConfirmsOnReleaseAndSlidingOutCancels()
    {
        var menu = _CreateMenu();
        Assert.IsFalse(menu.Down(FIRST_FINGER, new(OUTSIDE_X, OUTSIDE_Y)));
        Assert.IsFalse(menu.TryActive(out _));

        Assert.IsTrue(menu.Down(FIRST_FINGER, new(FIRST_X, MID_Y)));
        Assert.IsTrue(menu.TryActive(out var active));
        Assert.AreEqual(MenuInput.Confirm, active);
        Assert.IsFalse(menu.Down(SECOND_FINGER, new(SECOND_X, MID_Y)));
        Assert.IsFalse(menu.TryUp(SECOND_FINGER, new(SECOND_X, MID_Y), out _));

        menu.Move(FIRST_FINGER, new(OUTSIDE_X, OUTSIDE_Y));
        Assert.IsFalse(menu.TryActive(out _));
        menu.Move(FIRST_FINGER, new(FIRST_X, MID_Y));
        Assert.IsTrue(menu.TryActive(out var restored));
        Assert.AreEqual(MenuInput.Confirm, restored);

        Assert.IsTrue(menu.TryUp(FIRST_FINGER, new(FIRST_X, MID_Y), out var confirmed));
        Assert.AreEqual(MenuInput.Confirm, confirmed);
        Assert.IsFalse(menu.TryActive(out _));

        Assert.IsTrue(menu.Down(FIRST_FINGER, new(SECOND_X, MID_Y)));
        Assert.IsFalse(menu.TryUp(FIRST_FINGER, new(OUTSIDE_X, OUTSIDE_Y), out _));
        Assert.IsFalse(menu.TryActive(out _));
    }

    [TestMethod]
    public void CancelAndResetDropTheActiveFingerWithoutTriggering()
    {
        var menu = _CreateMenu();
        Assert.IsTrue(menu.Down(FIRST_FINGER, new(FIRST_X, MID_Y)));
        menu.Cancel(SECOND_FINGER);
        Assert.IsTrue(menu.TryActive(out _));
        menu.Cancel(FIRST_FINGER);
        Assert.IsFalse(menu.TryActive(out _));
        Assert.IsFalse(menu.TryUp(FIRST_FINGER, new(FIRST_X, MID_Y), out _));

        Assert.IsTrue(menu.Down(SECOND_FINGER, new(SECOND_X, MID_Y)));
        menu.Reset();
        Assert.IsFalse(menu.TryActive(out _));
        Assert.IsFalse(menu.TryUp(SECOND_FINGER, new(SECOND_X, MID_Y), out _));
    }

    [TestMethod]
    public void DegenerateRectContainsNoPoints()
    {
        var empty = new TouchRect(FIRST_LEFT, CARD_TOP, ZERO, CARD_HEIGHT);
        Assert.IsFalse(empty.Contains(new(FIRST_LEFT, CARD_TOP)));
    }

    private static TouchMenu<MenuInput> _CreateMenu() => new(
    [
        new(MenuInput.Confirm, new(FIRST_LEFT, CARD_TOP, CARD_WIDTH, CARD_HEIGHT)),
        new(MenuInput.Back, new(SECOND_LEFT, CARD_TOP, CARD_WIDTH, CARD_HEIGHT))
    ]);
}
