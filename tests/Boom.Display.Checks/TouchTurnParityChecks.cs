using Boom.Remake.Display;
using Boom.Remake.Engine.Touch;
using Boom.Remake.Player.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;
using static SDL.SDL_GamepadAxis;

namespace Boom.Display.Checks;

[TestClass]
[DoNotParallelize]
public sealed unsafe class TouchTurnParityChecks
{
    private const int NONE = 0, WIDTH = 160, HEIGHT = 90;
    private const long LOOK_FINGER = 1;
    private const float ZERO = 0f, LOOK_X = 0.65f, LOOK_Y = 0.45f, DRAG_STEP = 0.01f;
    private const string TITLE = "Touch turn parity", DUMMY = "dummy", ENABLED = "1";

    [TestMethod]
    public void TouchRightAndLeftDragMatchLevelGamepadRightStickTurnSign()
    {
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        var background = SDL_GetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS);
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, ENABLED, SDL_HintPriority.SDL_HINT_OVERRIDE));
        try
        {
            using var window = new PlayWindow(TITLE, WIDTH, HEIGHT, SDL_WindowFlags.SDL_WINDOW_HIDDEN);
            using var pad = new LevelGamepad(window.Handle);
            var keys = new LevelKeyboard(window.Handle);
            var controls = new LyricControls(pad, keys);
            using var virtualPad = new LevelGamepadChecks.VirtualPad();
            _Pump(pad);
            pad.Handle(new() { window = new() { type = SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED, windowID = SDL_GetWindowID(window.Handle) } });

            var touch = new TouchPad(TouchPadLayout.Landscape);
            touch.Down(LOOK_FINGER, new(LOOK_X, LOOK_Y));

            virtualPad.Axis(SDL_GAMEPAD_AXIS_RIGHTX, short.MaxValue);
            _Pump(pad);
            touch.Move(LOOK_FINGER, new(LOOK_X + DRAG_STEP, LOOK_Y));
            var gamepadRight = controls.Arena().Turn;
            var touchRight = touch.Arena().Turn;
            Assert.IsGreaterThan(ZERO, gamepadRight);
            Assert.AreEqual(Math.Sign(gamepadRight), Math.Sign(touchRight));
            touch.FinishStep();

            virtualPad.Axis(SDL_GAMEPAD_AXIS_RIGHTX, short.MinValue);
            _Pump(pad);
            touch.Move(LOOK_FINGER, new(LOOK_X, LOOK_Y));
            var gamepadLeft = controls.Arena().Turn;
            var touchLeft = touch.Arena().Turn;
            Assert.IsLessThan(ZERO, gamepadLeft);
            Assert.AreEqual(Math.Sign(gamepadLeft), Math.Sign(touchLeft));
        }
        finally
        {
            if (background == null)
                SDL_ResetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS);
            else
                SDL_SetHintWithPriority(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, background, SDL_HintPriority.SDL_HINT_OVERRIDE);
        }
    }

    private static void _Pump(LevelGamepad pad)
    {
        SDL_UpdateJoysticks();
        SDL_PumpEvents();
        const uint FIRST = (uint)SDL_EventType.SDL_EVENT_FIRST, LAST = (uint)SDL_EventType.SDL_EVENT_LAST;
        var count = SDL_PeepEvents(null, NONE, SDL_EventAction.SDL_PEEKEVENT, FIRST, LAST);
        Assert.IsTrue(count >= NONE);
        var events = new SDL_Event[count];
        fixed (SDL_Event* buffer = events)
            Assert.AreEqual(count, SDL_PeepEvents(buffer, count, SDL_EventAction.SDL_GETEVENT, FIRST, LAST));
        Array.ForEach(events, pad.Handle);
    }
}
