using Boom.Remake.Engine.Touch;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class TouchPadChecks
{
    private const long STICK_FINGER = 1, JUMP_FINGER = 2, ATTACK_FINGER = 3, EXTRA_FINGER = 4;
    private const float ZERO = 0f, FULL = 1f, TOLERANCE = 0.001f;
    private const float STICK_X = 0.20f, STICK_Y = 0.65f, DRIFT_X = 0.21f, HALF_RIGHT_X = 0.28f, FAR_RIGHT_X = 0.50f, UP_Y = 0.45f;
    private const float SOUTH_X = 0.84f, SOUTH_Y = 0.80f, WEST_X = 0.74f, WEST_Y = 0.67f, EAST_X = 0.92f, EAST_Y = 0.67f;
    private const float LEFT_SHOULDER_X = 0.10f, RIGHT_SHOULDER_X = 0.90f, SHOULDER_Y = 0.12f, PAUSE_X = 0.50f, PAUSE_Y = 0.10f;
    private const float BAD_RADIUS = 0f, VALID_RADIUS = 0.1f, BAD_DEAD_ZONE = 0.1f, NEGATIVE_DEAD_ZONE = -0.01f;

    [TestMethod]
    public void FloatingStickAppliesDeadZoneClampsMagnitudeAndMapsToLyricInputs()
    {
        var pad = new TouchPad(TouchPadLayout.Landscape);
        pad.Down(STICK_FINGER, new(STICK_X, STICK_Y));
        Assert.IsTrue(pad.StickActive);
        Assert.AreEqual(ZERO, pad.StickX);
        Assert.AreEqual(ZERO, pad.StickY);

        pad.Move(STICK_FINGER, new(DRIFT_X, STICK_Y));
        Assert.AreEqual(ZERO, pad.StickX);

        pad.Move(STICK_FINGER, new(HALF_RIGHT_X, STICK_Y));
        Assert.IsTrue(pad.StickX is > ZERO and < FULL);

        pad.Move(STICK_FINGER, new(FAR_RIGHT_X, STICK_Y));
        Assert.AreEqual(FULL, pad.StickX, TOLERANCE);
        Assert.AreEqual(-FULL, pad.Chase().Side, TOLERANCE);
        Assert.AreEqual(FULL, pad.Arena().Side, TOLERANCE);

        pad.Move(STICK_FINGER, new(STICK_X, UP_Y));
        Assert.AreEqual(-FULL, pad.StickY, TOLERANCE);
        Assert.AreEqual(FULL, pad.Arena().Forward, TOLERANCE);

        pad.Down(EXTRA_FINGER, new(STICK_X, STICK_Y));
        pad.Move(EXTRA_FINGER, new(FAR_RIGHT_X, STICK_Y));
        Assert.AreEqual(ZERO, pad.StickX, TOLERANCE);

        pad.Up(STICK_FINGER);
        Assert.IsFalse(pad.StickActive);
        Assert.AreEqual(ZERO, pad.StickX);
        Assert.AreEqual(ZERO, pad.StickY);
    }

    [TestMethod]
    public void MultiTouchButtonsKeepPendingTapsUntilFinishStepAndSurviveStickMotion()
    {
        var pad = new TouchPad(TouchPadLayout.Landscape);
        pad.Down(STICK_FINGER, new(STICK_X, STICK_Y));
        pad.Move(STICK_FINGER, new(FAR_RIGHT_X, STICK_Y));

        pad.Down(JUMP_FINGER, new(SOUTH_X, SOUTH_Y));
        pad.Up(JUMP_FINGER);
        Assert.IsTrue(pad.Pressed(TouchButton.South));
        Assert.IsFalse(pad.Held(TouchButton.South));
        Assert.IsTrue(pad.Chase().Jump);
        Assert.IsTrue(pad.Arena().Jump);
        Assert.IsFalse(pad.Arena().HoldJump);
        pad.FinishStep();
        Assert.IsFalse(pad.Pressed(TouchButton.South));

        pad.Down(JUMP_FINGER, new(SOUTH_X, SOUTH_Y));
        pad.Down(ATTACK_FINGER, new(WEST_X, WEST_Y));
        var arena = pad.Arena();
        Assert.IsTrue(arena.HoldJump);
        Assert.IsTrue(arena.Attack);
        Assert.AreEqual(FULL, arena.Side, TOLERANCE);

        pad.Down(EXTRA_FINGER, new(EAST_X, EAST_Y));
        Assert.IsTrue(pad.Arena().Slam);
        pad.Up(EXTRA_FINGER);

        pad.Down(EXTRA_FINGER, new(RIGHT_SHOULDER_X, SHOULDER_Y));
        Assert.IsTrue(pad.Arena().NextHero);
        pad.Up(EXTRA_FINGER);

        pad.Down(EXTRA_FINGER, new(PAUSE_X, PAUSE_Y));
        Assert.IsTrue(pad.Leave);
        pad.Reset();
        Assert.IsFalse(pad.StickActive);
        Assert.IsFalse(pad.Held(TouchButton.South));
        Assert.IsFalse(pad.Pressed(TouchButton.South));
        Assert.IsFalse(pad.Leave);
    }

    [TestMethod]
    public void ShoulderButtonInsideLeftHalfTakesPrecedenceOverFloatingStick()
    {
        var pad = new TouchPad(TouchPadLayout.Landscape);
        pad.Down(EXTRA_FINGER, new(LEFT_SHOULDER_X, SHOULDER_Y));
        Assert.IsTrue(pad.Held(TouchButton.LeftShoulder));
        Assert.IsTrue(pad.Pressed(TouchButton.LeftShoulder));
        Assert.IsFalse(pad.StickActive);
    }

    [TestMethod]
    public void InvalidStickLayoutParametersAreRejected()
    {
        var area = TouchPadLayout.Landscape.Stick.CaptureArea;
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(new(new(area, BAD_RADIUS, ZERO), [])));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(new(new(area, VALID_RADIUS, BAD_DEAD_ZONE), [])));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(new(new(area, VALID_RADIUS, NEGATIVE_DEAD_ZONE), [])));
    }
}
