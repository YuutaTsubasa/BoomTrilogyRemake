using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class MenuStickChecks
{
    private const ulong START = 1000, BEFORE_REPEAT = 1399, FIRST_REPEAT = 1400, SECOND_REPEAT = 1550, LATE = 9000;
    private const short DRIFT = 9000, HALF = 13000, ENGAGE = 17000;

    [TestMethod]
    public void HeldStickRepeatsOnceAfterTheInitialDelayAndNeverCatchesUpInABurst()
    {
        var stick = new MenuStick();
        Assert.IsNull(stick.Move(DRIFT, START));
        Assert.IsNull(stick.Move(HALF, START));
        Assert.AreEqual(MenuInput.Next, stick.Move(ENGAGE, START));
        Assert.IsNull(stick.Move(HALF, BEFORE_REPEAT));
        Assert.IsNull(stick.Repeat(BEFORE_REPEAT));
        Assert.AreEqual(MenuInput.Next, stick.Repeat(FIRST_REPEAT));
        Assert.AreEqual(MenuInput.Next, stick.Repeat(SECOND_REPEAT));
        Assert.AreEqual(MenuInput.Next, stick.Repeat(LATE));
        Assert.IsNull(stick.Repeat(LATE));
    }

    [TestMethod]
    public void HoldingADiagonalMovesOnceAndReleasingTheActiveAxisChangesDirection()
    {
        var stick = new MenuStick();
        Assert.AreEqual(MenuInput.Previous, stick.MoveVertical(short.MinValue, START));
        Assert.IsNull(stick.Move(short.MaxValue, START));
        Assert.IsNull(stick.MoveVertical(-HALF, START));
        Assert.AreEqual(MenuDirection.Up, stick.Direction);
        Assert.AreEqual(MenuInput.Next, stick.MoveVertical(-DRIFT, START));
        Assert.AreEqual(MenuDirection.Right, stick.Direction);
        Assert.IsNull(stick.Repeat(BEFORE_REPEAT));
        Assert.AreEqual(MenuInput.Next, stick.Repeat(FIRST_REPEAT));
        Assert.IsNull(stick.Move(DRIFT, FIRST_REPEAT));
        Assert.IsNull(stick.Direction);
        Assert.IsNull(stick.Repeat(LATE));
        Assert.AreEqual(MenuInput.Next, stick.MoveVertical(short.MaxValue, LATE));
        Assert.AreEqual(MenuDirection.Down, stick.Direction);
    }

    [TestMethod]
    public void ResetClearsBothAxesAndThePendingRepeat()
    {
        var stick = new MenuStick();
        Assert.AreEqual(MenuInput.Next, stick.Move(short.MaxValue, START));
        Assert.IsNull(stick.MoveVertical(short.MinValue, START));
        stick.Reset();
        Assert.IsNull(stick.Direction);
        Assert.IsNull(stick.Repeat(LATE));
        Assert.IsNull(stick.Move(DRIFT, LATE));
        Assert.AreEqual(MenuInput.Next, stick.Move(ENGAGE, LATE));
    }

    [TestMethod]
    public void ReleasingReversingAndChangingInputDoNotRepeatTheOldDirection()
    {
        var stick = new MenuStick();
        Assert.AreEqual(MenuInput.Previous, stick.Move(short.MinValue, START));
        Assert.IsNull(stick.Move(HALF, START));
        Assert.IsNull(stick.Repeat(FIRST_REPEAT));
        Assert.AreEqual(MenuInput.Next, stick.Move(ENGAGE, FIRST_REPEAT));
        Assert.AreEqual(MenuInput.Previous, stick.Move(-ENGAGE, FIRST_REPEAT));
        stick.Suspend();
        Assert.IsNull(stick.Move(-ENGAGE, LATE));
        Assert.IsNull(stick.Repeat(LATE));
        Assert.IsNull(stick.Move(DRIFT, LATE));
        Assert.AreEqual(MenuInput.Previous, stick.Move(-ENGAGE, LATE));
    }
}
