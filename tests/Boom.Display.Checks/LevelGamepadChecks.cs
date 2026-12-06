using System.Diagnostics.CodeAnalysis;
using Boom.Remake.Display;
using Boom.Remake.Player.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;
using static SDL.SDL_GamepadAxis;
using static SDL.SDL_GamepadButton;

namespace Boom.Display.Checks;

[TestClass]
[DoNotParallelize]
public sealed unsafe class LevelGamepadChecks
{
    internal sealed class VirtualPad : IDisposable
    {
        private readonly SDL_JoystickID _id;
        public SDL_JoystickID Id => _id;
        private SDL_Joystick* _joystick;

        public VirtualPad()
        {
            SDL_INIT_INTERFACE(out SDL_VirtualJoystickDesc descriptor);
            descriptor.type = (ushort)SDL_JoystickType.SDL_JOYSTICK_TYPE_GAMEPAD;
            descriptor.nbuttons = (ushort)SDL_GamepadButton.SDL_GAMEPAD_BUTTON_COUNT;
            descriptor.naxes = (ushort)SDL_GamepadAxis.SDL_GAMEPAD_AXIS_COUNT;
            _id = SDL_AttachVirtualJoystick(&descriptor);
            Assert.AreNotEqual((SDL_JoystickID)NONE, _id);
            _joystick = SDL_OpenJoystick(_id);
            Assert.IsTrue(_joystick != null);
        }

        public void Button(bool down) => Button(SDL_GAMEPAD_BUTTON_SOUTH, down);
        public void Button(SDL_GamepadButton button, bool down) => Assert.IsTrue(SDL_SetJoystickVirtualButton(_joystick, (int)button, down));
        public void Axis(short value) => Axis(SDL_GAMEPAD_AXIS_LEFTX, value);
        public void Axis(SDL_GamepadAxis axis, short value) => Assert.IsTrue(SDL_SetJoystickVirtualAxis(_joystick, (int)axis, value));

        public void Dispose()
        {
            if (_joystick == null)
                return;

            SDL_CloseJoystick(_joystick);
            _joystick = null;
            Assert.IsTrue(SDL_DetachVirtualJoystick(_id));
        }
    }

    private const int NONE = 0;
    private const float CENTER = 0f, FULL = 1f;
    private const int WIDTH = 160, HEIGHT = 90;
    private const short DRIFT = 7000, PARTIAL = 19000;
    private const string TITLE = "Level input", DUMMY = "dummy", ENABLED = "1";

    [TestMethod]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP016", Justification = "The check disposes early on purpose to test what happens after Dispose.")]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP017", Justification = "The check disposes early on purpose to test what happens after Dispose.")]
    public void VirtualPadsKeepPendingTapsUntilAStepAndTransferControlAfterRemovalAndOnlyTheActivePadSetsPrompts()
    {
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        var background = SDL_GetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS);
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, ENABLED, SDL_HintPriority.SDL_HINT_OVERRIDE));
        try
        {
            using var window = new PlayWindow(TITLE, WIDTH, HEIGHT, SDL_WindowFlags.SDL_WINDOW_HIDDEN);
            using var level = new LevelGamepad(window.Handle);
            using var spare = new VirtualPad();
            using var player = new VirtualPad();
            var keys = new LevelKeyboard(window.Handle);
            LyricPromptDevice? prompts = null;
            Pump();
            prompts = new LyricPromptDevice(level.Connected);
            Assert.IsFalse(prompts.Gamepad);
            Focus(true);
            player.Button(true);
            Pump();
            Assert.IsTrue(prompts.Gamepad);
            player.Button(false);
            Pump();
            Assert.IsTrue(level.Pressed(SDL_GAMEPAD_BUTTON_SOUTH));
            Assert.IsFalse(level.Held(SDL_GAMEPAD_BUTTON_SOUTH));
            level.FinishStep();
            Assert.IsFalse(level.Pressed(SDL_GAMEPAD_BUTTON_SOUTH));

            Key();
            Assert.IsFalse(prompts.Gamepad);
            player.Axis(DRIFT);
            Pump();
            Assert.AreEqual(CENTER, level.Axis(SDL_GAMEPAD_AXIS_LEFTX));
            Assert.IsFalse(prompts.Gamepad);
            player.Axis(PARTIAL);
            Pump();
            Assert.IsTrue(level.Axis(SDL_GAMEPAD_AXIS_LEFTX) is > CENTER and < FULL);
            Assert.IsTrue(prompts.Gamepad);
            Key();
            Assert.IsFalse(prompts.Gamepad);
            spare.Axis(short.MinValue);
            Pump();
            Assert.IsTrue(level.Axis(SDL_GAMEPAD_AXIS_LEFTX) > CENTER);
            Assert.IsFalse(prompts.Gamepad);

            player.Button(true);
            Pump();
            Focus(false);
            Assert.IsFalse(level.Pressed(SDL_GAMEPAD_BUTTON_SOUTH));
            Assert.IsFalse(level.Held(SDL_GAMEPAD_BUTTON_SOUTH));
            Assert.AreEqual(CENTER, level.Axis(SDL_GAMEPAD_AXIS_LEFTX));
            Focus(true);
            Assert.IsFalse(level.Pressed(SDL_GAMEPAD_BUTTON_SOUTH));

            player.Dispose();
            Pump();
            Key();
            spare.Button(true);
            Pump();
            Assert.IsTrue(level.Pressed(SDL_GAMEPAD_BUTTON_SOUTH));
            Assert.IsTrue(prompts.Gamepad);
            Assert.IsTrue(level.Held(SDL_GAMEPAD_BUTTON_SOUTH));
            Assert.AreEqual(-FULL, level.Axis(SDL_GAMEPAD_AXIS_LEFTX));
            spare.Dispose();
            level.Dispose();
            Assert.IsFalse(level.Pressed(SDL_GAMEPAD_BUTTON_SOUTH));

            void Focus(bool active) => Handle(new() { window = new() {
                type = active ? SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED : SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST,
                windowID = SDL_GetWindowID(window.Handle)
            } });

            void Key() => Handle(new() { key = new() {
                type = SDL_EventType.SDL_EVENT_KEY_DOWN, windowID = SDL_GetWindowID(window.Handle), scancode = SDL_Scancode.SDL_SCANCODE_SPACE
            } });

            void Handle(SDL_Event evt)
            {
                level.Handle(evt);
                keys.Handle(evt);
                prompts?.Handle(evt, level, keys);
            }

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
                Array.ForEach(events, Handle);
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
}
