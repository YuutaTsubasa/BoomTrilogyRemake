using Boom.Remake.Engine.Touch;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class TouchPadChecks
{
    private const long STICK_FINGER = 1, JUMP_FINGER = 2, ATTACK_FINGER = 3, EXTRA_FINGER = 4, LOOK_FINGER = 5;
    private const float ZERO = 0f, FULL = 1f, HALF = 0.5f, TOLERANCE = 0.001f;
    private const float STICK_X = 0.20f, STICK_Y = 0.65f, DRIFT_X = 0.21f, HALF_RIGHT_X = 0.28f, FAR_RIGHT_X = 0.50f, UP_Y = 0.45f;
    private const float LOOK_X = 0.60f, LOOK_Y = 0.40f, LOOK_HALF_STEP = 0.01f, LOOK_LARGE_STEP = 0.08f, LOOK_PIXEL_DRAG = 10.8f;
    private const float SOUTH_X = 0.84f, SOUTH_Y = 0.80f, WEST_X = 0.76f, WEST_Y = 0.67f, EAST_X = 0.92f, EAST_Y = 0.67f;
    private const float LEFT_SHOULDER_X = 0.10f, RIGHT_SHOULDER_X = 0.90f, SHOULDER_Y = 0.12f, PAUSE_X = 0.50f, PAUSE_Y = 0.10f;
    private const float BAD_RADIUS = 0f, VALID_RADIUS = 0.1f, BAD_DEAD_ZONE = 0.1f, NEGATIVE_DEAD_ZONE = -0.01f;
    private const float SCREEN_WIDTH = 1920f, SCREEN_HEIGHT = 1080f, ASPECT_16_9 = SCREEN_WIDTH / SCREEN_HEIGHT;
    private const float PIXEL_DRAG = 100f, CIRCLE_MARGIN = 0.06f, NEGATIVE_ASPECT = -1f;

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
    public void EqualPixelDragsAndButtonCirclesStayIsotropicOnWidescreen()
    {
        var pad = new TouchPad(TouchPadLayout.Landscape, ASPECT_16_9);
        var dx = PIXEL_DRAG / SCREEN_WIDTH;
        var dy = PIXEL_DRAG / SCREEN_HEIGHT;
        pad.Down(STICK_FINGER, new(STICK_X, STICK_Y));
        pad.Move(STICK_FINGER, new(STICK_X + dx, STICK_Y));
        var horizontal = pad.StickX;
        Assert.IsTrue(horizontal is > ZERO and < FULL);

        pad.Move(STICK_FINGER, new(STICK_X, STICK_Y - dy));
        var vertical = -pad.StickY;
        Assert.AreEqual(horizontal, vertical, TOLERANCE);

        pad.Move(STICK_FINGER, new(STICK_X + dx, STICK_Y - dy));
        Assert.AreEqual(pad.StickX, -pad.StickY, TOLERANCE);
        pad.Up(STICK_FINGER);

        var insideHorizontal = new TouchPoint(SOUTH_X + CIRCLE_MARGIN / ASPECT_16_9, SOUTH_Y);
        var outsideHorizontal = new TouchPoint(SOUTH_X + CIRCLE_MARGIN, SOUTH_Y);
        pad.Down(JUMP_FINGER, outsideHorizontal);
        Assert.IsFalse(pad.Held(TouchButton.South));
        pad.Down(JUMP_FINGER, insideHorizontal);
        Assert.IsTrue(pad.Held(TouchButton.South));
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
        var pad = new TouchPad(TouchPadLayout.Landscape, ASPECT_16_9);
        pad.Down(EXTRA_FINGER, new(LEFT_SHOULDER_X, SHOULDER_Y));
        Assert.IsTrue(pad.Held(TouchButton.LeftShoulder));
        Assert.IsTrue(pad.Pressed(TouchButton.LeftShoulder));
        Assert.IsFalse(pad.StickActive);
    }

    [TestMethod]
    public void RightHalfDragControlsArenaTurnIsotropicallyAlongSideStickAndButtons()
    {
        var pad = new TouchPad(TouchPadLayout.Landscape, ASPECT_16_9);
        pad.Down(STICK_FINGER, new(STICK_X, STICK_Y));
        pad.Move(STICK_FINGER, new(FAR_RIGHT_X, STICK_Y));
        pad.Down(JUMP_FINGER, new(SOUTH_X, SOUTH_Y));
        Assert.IsFalse(pad.LookActive);

        pad.Down(LOOK_FINGER, new(LOOK_X, LOOK_Y));
        Assert.IsTrue(pad.LookActive);
        Assert.AreEqual(ZERO, pad.Turn);

        var dragX = LOOK_PIXEL_DRAG / SCREEN_WIDTH;
        pad.Move(LOOK_FINGER, new(LOOK_X + dragX, LOOK_Y));
        Assert.AreEqual(HALF, pad.Turn, TOLERANCE);
        Assert.AreEqual(HALF, pad.Arena().Turn, TOLERANCE);
        Assert.AreEqual(FULL, pad.Arena().Side, TOLERANCE);
        Assert.IsTrue(pad.Arena().HoldJump);

        pad.FinishStep();
        Assert.AreEqual(ZERO, pad.Turn);
        Assert.IsTrue(pad.LookActive);

        pad.Move(LOOK_FINGER, new(LOOK_X - LOOK_LARGE_STEP, LOOK_Y));
        Assert.AreEqual(-FULL, pad.Turn, TOLERANCE);

        pad.Down(EXTRA_FINGER, new(LOOK_X, LOOK_Y));
        pad.Move(EXTRA_FINGER, new(LOOK_X + LOOK_LARGE_STEP, LOOK_Y));
        Assert.AreEqual(-FULL, pad.Turn, TOLERANCE);

        pad.Up(LOOK_FINGER);
        Assert.IsFalse(pad.LookActive);
        Assert.AreEqual(-FULL, pad.Turn, TOLERANCE);
        pad.FinishStep();
        Assert.AreEqual(ZERO, pad.Turn);

        pad.Down(LOOK_FINGER, new(LOOK_X, LOOK_Y));
        pad.Move(LOOK_FINGER, new(LOOK_X + LOOK_HALF_STEP, LOOK_Y));
        Assert.IsGreaterThan(ZERO, pad.Turn);
        pad.Cancel(LOOK_FINGER);
        Assert.IsFalse(pad.LookActive);
        Assert.AreEqual(ZERO, pad.Turn);
    }

    [TestMethod]
    public void InvalidStickLayoutAndAspectRatiosAreRejected()
    {
        var stickArea = TouchPadLayout.Landscape.Stick.CaptureArea;
        var look = TouchPadLayout.Landscape.Look;
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(new(new(stickArea, BAD_RADIUS, ZERO), look, [])));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(new(new(stickArea, VALID_RADIUS, BAD_DEAD_ZONE), look, [])));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(new(new(stickArea, VALID_RADIUS, NEGATIVE_DEAD_ZONE), look, [])));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(new(TouchPadLayout.Landscape.Stick, new(look.CaptureArea, ZERO), [])));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(new(TouchPadLayout.Landscape.Stick, new(look.CaptureArea, NEGATIVE_ASPECT), [])));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(new(TouchPadLayout.Landscape.Stick, new(look.CaptureArea, float.NaN), [])));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(TouchPadLayout.Landscape, ZERO));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(TouchPadLayout.Landscape, NEGATIVE_ASPECT));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(TouchPadLayout.Landscape, float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchPad(TouchPadLayout.Landscape, float.PositiveInfinity));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new TouchCircle(new(SOUTH_X, SOUTH_Y), VALID_RADIUS).Contains(new(SOUTH_X, SOUTH_Y), ZERO));
    }
}
