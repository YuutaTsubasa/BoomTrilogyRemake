using System.Numerics;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using Boom.Remake.Engine.Lyric;
using Boom.Remake.Player;
using Boom.Remake.Player.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;
using static SDL.SDL_GamepadAxis;
using static SDL.SDL_GamepadButton;
using static SDL.SDL_Scancode;

namespace Boom.Display.Checks;

[TestClass]
[DoNotParallelize]
public sealed unsafe class LyricControlsChecks
{
    private delegate void Body(PlayWindow window, LevelKeyboard keys, LyricControls controls, LevelGamepad pad, Action pump);

    private const int NONE = 0, WIDTH = 160, HEIGHT = 90;
    private const float FULL = 1f, CENTER = 0f;
    private const string TITLE = "Lyric controls", DUMMY = "dummy", ENABLED = "1";

    [TestMethod]
    public void PlanarActionsUseEdgesFromKeyboardAndGamepad()
    {
        _Run((window, keys, _, pad, pump) =>
        {
            _Focus(window, true, keys.Handle, pad.Handle);
            var controls = new PlanarControls(pad, keys);
            _Key(window, keys, SDL_SCANCODE_X, true);
            _Key(window, keys, SDL_SCANCODE_X, false);
            _Key(window, keys, SDL_SCANCODE_TAB, true);
            _Key(window, keys, SDL_SCANCODE_TAB, false);
            _Key(window, keys, SDL_SCANCODE_W, true);
            _Key(window, keys, SDL_SCANCODE_E, true);
            _Key(window, keys, SDL_SCANCODE_E, false);
            var pressed = controls.TakeStep();
            Assert.IsFalse(pressed.AbilityHeld);
            Assert.IsTrue(pressed.AttackPressed);
            Assert.IsTrue(pressed.SwitchPressed);
            Assert.IsTrue(pressed.InteractPressed);
            Assert.AreEqual(FULL, pressed.Vertical);
            _Key(window, keys, SDL_SCANCODE_W, false);
            Assert.AreEqual(default, controls.TakeStep());

            _Key(window, keys, SDL_SCANCODE_X, true);
            Assert.IsTrue(controls.TakeStep().AbilityHeld);
            Assert.AreEqual(new PlanarMotionInput(CENTER, false, AbilityHeld: true), controls.TakeStep());
            _Key(window, keys, SDL_SCANCODE_X, false);
            Assert.AreEqual(default, controls.TakeStep());

            using var player = new LevelGamepadChecks.VirtualPad();
            pump();
            player.Button(SDL_GAMEPAD_BUTTON_WEST, true);
            player.Button(SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER, true);
            player.Button(SDL_GAMEPAD_BUTTON_NORTH, true);
            player.Button(SDL_GAMEPAD_BUTTON_DPAD_DOWN, true);
            pump();
            pressed = controls.TakeStep();
            Assert.IsTrue(pressed.AttackPressed);
            Assert.IsTrue(pressed.SwitchPressed);
            Assert.IsTrue(pressed.InteractPressed);
            Assert.IsTrue(pressed.AbilityHeld);
            Assert.AreEqual(-FULL, pressed.Vertical);
            Assert.AreEqual(new PlanarMotionInput(CENTER, false, AbilityHeld: true, Vertical: -FULL), controls.TakeStep());
            player.Button(SDL_GAMEPAD_BUTTON_WEST, false);
            player.Button(SDL_GAMEPAD_BUTTON_DPAD_DOWN, false);
            pump();
            Assert.AreEqual(default, controls.TakeStep());
        });
    }

    [TestMethod]
    public void PlanarMovementConsumesAShortKeyTapAndAHeldGamepadButtonOnce()
    {
        const float SPAN = 4f, ACCEL = 60f, GRAVITY = 60f, JUMP = 10f, MAX_FALL = 8f, SPEED = 6f;
        const float HALF = .5f, RADIUS = .25f, SNAP = .1f;
        var terrain = new PlanarTerrain([new(new(-SPAN, CENTER), new(SPAN, CENTER), Vector2.UnitY)]);
        var tuning = new PlanarMotionTuning(SPEED, ACCEL, GRAVITY, MAX_FALL, JUMP);
        var body = new PlanarBody(RADIUS, FULL, SNAP, HALF);
        var start = new PlanarMotion(Vector2.Zero, Vector2.Zero, true);
        _Run((window, keys, _, pad, pump) =>
        {
            _Focus(window, true, keys.Handle, pad.Handle);
            var controls = new PlanarControls(pad, keys);
            _Key(window, keys, SDL_SCANCODE_D, true);
            _Key(window, keys, SDL_SCANCODE_SPACE, true);
            _Key(window, keys, SDL_SCANCODE_SPACE, false);
            var keyboard = controls.Step(start, tuning, terrain, body);
            Assert.IsGreaterThan(CENTER, keyboard.Feet.X);
            Assert.IsGreaterThan(CENTER, keyboard.Feet.Y);
            Assert.IsTrue(controls.Step(start, tuning, terrain, body).Grounded);
            _Key(window, keys, SDL_SCANCODE_D, false);

            using var player = new LevelGamepadChecks.VirtualPad();
            pump();
            player.Axis(SDL_GAMEPAD_AXIS_LEFTX, short.MinValue);
            player.Button(SDL_GAMEPAD_BUTTON_SOUTH, true);
            pump();
            var gamepad = controls.Step(start, tuning, terrain, body);
            Assert.IsLessThan(CENTER, gamepad.Feet.X);
            Assert.IsGreaterThan(CENTER, gamepad.Feet.Y);
            Assert.IsTrue(controls.Step(start, tuning, terrain, body).Grounded);
        });
    }

    [TestMethod]
    public void KeyboardDrivesTheChaseAndArenaOnlyWhileTheWindowHasFocus()
    {
        _Run((window, keys, controls, _, _) =>
        {
            _Focus(window, true, keys.Handle);
            Array.ForEach(new[] { SDL_SCANCODE_W, SDL_SCANCODE_D, SDL_SCANCODE_RIGHT, SDL_SCANCODE_SPACE, SDL_SCANCODE_X, SDL_SCANCODE_C, SDL_SCANCODE_TAB }, key => _Key(window, keys, key, true));
            Assert.AreEqual(new ArenaInput(FULL, FULL, FULL, true, true, true, HoldJump: true, NextHero: true), controls.Arena());
            Assert.AreEqual(new ChaseInput(-FULL, true), controls.Chase());
            Assert.IsFalse(controls.Leave);

            controls.FinishStep();
            _Key(window, keys, SDL_SCANCODE_SPACE, true);
            Assert.AreEqual(new ArenaInput(FULL, FULL, FULL, HoldJump: true), controls.Arena());
            _Key(window, keys, SDL_SCANCODE_D, false);
            _Key(window, keys, SDL_SCANCODE_A, true);
            Assert.AreEqual(new ChaseInput(FULL, false), controls.Chase());
            _Key(window, keys, SDL_SCANCODE_ESCAPE, true);
            Assert.IsTrue(controls.Leave);

            _Focus(window, false, keys.Handle);
            Assert.AreEqual(default, controls.Arena());
            Assert.IsFalse(controls.Leave);
            _Key(window, keys, SDL_SCANCODE_SPACE, true);
            _Focus(window, true, keys.Handle);
            Assert.AreEqual(default, controls.Arena());
            Assert.AreEqual(default, controls.Chase());

            _Key(window, keys, SDL_SCANCODE_SPACE, true, repeat: true);
            _Key(window, keys, SDL_SCANCODE_W, true, repeat: true);
            Assert.AreEqual(new ArenaInput(FULL, CENTER, CENTER, HoldJump: true), controls.Arena());
            Assert.IsTrue(keys.Held(SDL_SCANCODE_SPACE));
        });
    }

    [TestMethod]
    public void GamepadSticksAndButtonsFollowTheReadmeMapping()
    {
        _Run((window, keys, controls, pad, pump) =>
        {
            _Focus(window, true, keys.Handle, pad.Handle);
            pump();
            using var player = new LevelGamepadChecks.VirtualPad();
            pump();
            player.Axis(SDL_GAMEPAD_AXIS_LEFTY, short.MinValue);
            player.Axis(SDL_GAMEPAD_AXIS_RIGHTX, short.MaxValue);
            Array.ForEach(new[] { SDL_GAMEPAD_BUTTON_DPAD_RIGHT, SDL_GAMEPAD_BUTTON_SOUTH, SDL_GAMEPAD_BUTTON_WEST, SDL_GAMEPAD_BUTTON_EAST, SDL_GAMEPAD_BUTTON_START,
                SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER }, button => player.Button(button, true));
            pump();
            Assert.AreEqual(new ArenaInput(FULL, FULL, FULL, true, true, true, HoldJump: true, NextHero: true), controls.Arena());
            Assert.AreEqual(new ChaseInput(-FULL, true), controls.Chase());
            Assert.IsTrue(controls.Leave);

            controls.FinishStep();
            Assert.IsFalse(controls.Leave);
            Assert.AreEqual(new ArenaInput(FULL, FULL, FULL, HoldJump: true), controls.Arena());
            _Key(window, keys, SDL_SCANCODE_A, true);
            Assert.AreEqual(CENTER, controls.Arena().Side);
        });
    }

    private static void _Run(Body body)
    {
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        var background = SDL_GetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS);
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, ENABLED, SDL_HintPriority.SDL_HINT_OVERRIDE));
        try
        {
            using var window = new PlayWindow(TITLE, WIDTH, HEIGHT, SDL_WindowFlags.SDL_WINDOW_HIDDEN);
            using var pad = new LevelGamepad(window.Handle);
            var keys = new LevelKeyboard(window.Handle);
            body(window, keys, new LyricControls(pad, keys), pad, Pump);

            void Pump()
            {
                SDL_UpdateJoysticks();
                SDL_PumpEvents();
                const uint FIRST = (uint)SDL_EventType.SDL_EVENT_FIRST, LAST = (uint)SDL_EventType.SDL_EVENT_LAST;
                var count = SDL_PeepEvents(null, NONE, SDL_EventAction.SDL_PEEKEVENT, FIRST, LAST);
                Assert.IsTrue(count >= NONE);
                var events = new SDL_Event[count];
                fixed (SDL_Event* buffer = events)
                    Assert.AreEqual(count, SDL_PeepEvents(buffer, count, SDL_EventAction.SDL_GETEVENT, FIRST, LAST));
                Array.ForEach(events, evt =>
                {
                    pad.Handle(evt);
                    keys.Handle(evt);
                });
            }
        }
        finally
        {
            if (background == null)
                SDL_ResetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS);
            else
                SDL_SetHintWithPriority(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, background, SDL_HintPriority.SDL_HINT_OVERRIDE);
        }
    }

    private static void _Focus(PlayWindow window, bool active, params Action<SDL_Event>[] handlers)
    {
        var evt = new SDL_Event { window = new() {
            type = active ? SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED : SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST,
            windowID = SDL_GetWindowID(window.Handle) } };
        Array.ForEach(handlers, handle => handle(evt));
    }

    private static void _Key(PlayWindow window, LevelKeyboard keys, SDL_Scancode key, bool down, bool repeat = false) => keys.Handle(new() { key = new() {
        type = down ? SDL_EventType.SDL_EVENT_KEY_DOWN : SDL_EventType.SDL_EVENT_KEY_UP,
        windowID = SDL_GetWindowID(window.Handle), scancode = key, down = down, repeat = repeat } });
}
