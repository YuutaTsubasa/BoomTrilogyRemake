using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;
using static SDL.SDL_GamepadButton;

namespace Boom.Display.Checks;

public sealed unsafe partial class TrilogyPickerChecks
{
    [TestMethod]
    [DataRow(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX)]
    [DataRow(SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY)]
    public void VirtualPadNavigatesAndCancelsDeletionBeforeOpeningTheExistingFile(SDL_GamepadAxis axis)
    {
        const string TITLE = "Pad input", SAVES = "pad-saves", KEY = "crystal", DATA = "isolated save", ENABLED = "1";
        const ushort BUTTONS = (ushort)SDL_GAMEPAD_BUTTON_DPAD_RIGHT + 1, AXES = (ushort)SDL_GamepadAxis.SDL_GAMEPAD_AXIS_COUNT;
        const int SECOND_GAME = 1, FIRST_FILE = 0;
        const short CENTER = 0;
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, ENABLED, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var other = new PlayWindow(TITLE, WIDTH, HEIGHT, SDL_WindowFlags.SDL_WINDOW_HIDDEN);
        using var window = PlayWindow.Resizable(TITLE, WIDTH, HEIGHT);
        using var bundle = new LocalBundleReader(_Pack());
        var saves = _directory.CreateSubdirectory(SAVES);
        var slot = new SaveSlotFiles(saves.FullName, KEY, FIRST_FILE);
        File.WriteAllText(slot.Path, DATA);
        Assert.IsTrue(SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD));
        SDL_INIT_INTERFACE(out SDL_VirtualJoystickDesc descriptor);
        descriptor.type = (ushort)SDL_JoystickType.SDL_JOYSTICK_TYPE_GAMEPAD;
        descriptor.nbuttons = BUTTONS;
        descriptor.naxes = AXES;
        var id = SDL_AttachVirtualJoystick(&descriptor);
        var pad = SDL_OpenGamepad(id);
        try
        {
            Assert.IsTrue(pad != null);
            var stick = SDL_GetGamepadJoystick(pad);
            SDL_GamepadButton[] route = [SDL_GAMEPAD_BUTTON_START, SDL_GAMEPAD_BUTTON_SOUTH,
                SDL_GAMEPAD_BUTTON_NORTH, SDL_GAMEPAD_BUTTON_DPAD_RIGHT, SDL_GAMEPAD_BUTTON_SOUTH, SDL_GAMEPAD_BUTTON_EAST, SDL_GAMEPAD_BUTTON_SOUTH];
            using var bindings = SDL_GetGamepadBindings(pad);
            Assert.IsNotNull(bindings);
            var movement = Enumerable.Range(FIRST, bindings.Count).Select(i => bindings[i])
                .Single(binding => binding.output_type == SDL_GamepadBindingType.SDL_GAMEPAD_BINDTYPE_AXIS
                    && binding.output.axis.axis == axis);
            Focus(window, SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED);
            Focus(window, SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);
            Focus(other, SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED);
            _Press(other, SDL_Scancode.SDL_SCANCODE_ESCAPE);
            var backgroundBack = new SDL_Event { gbutton = new() { type = SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN,
                which = id, button = (byte)SDL_GAMEPAD_BUTTON_EAST } };
            Assert.IsTrue(SDL_PushEvent(&backgroundBack));
            Focus(window, SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED);
            Focus(other, SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);
            Assert.IsTrue(SDL_SetJoystickVirtualAxis(stick, movement.input.axis.axis, short.MaxValue));
            SDL_UpdateJoysticks();
            Assert.IsTrue(SDL_SetJoystickVirtualAxis(stick, movement.input.axis.axis, CENTER));
            SDL_UpdateJoysticks();
            var buttons = Enumerable.Range(FIRST, bindings.Count).Select(i => bindings[i])
                .Where(binding => binding.output_type == SDL_GamepadBindingType.SDL_GAMEPAD_BINDTYPE_BUTTON)
                .ToDictionary(binding => binding.output.button, binding => binding.input.button);
            Array.ForEach(route, button =>
            {
                Assert.IsTrue(SDL_SetJoystickVirtualButton(stick, buttons[button], true));
                SDL_UpdateJoysticks();
                Assert.IsTrue(SDL_SetJoystickVirtualButton(stick, buttons[button], false));
                SDL_UpdateJoysticks();
            });
            var stop = new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_QUIT };
            Assert.IsTrue(SDL_PushEvent(&stop));
            var selected = BundledTrilogyMenu.Run(window, bundle, saves.FullName);
            Assert.AreEqual(MenuPage.Play, selected.Page);
            Assert.AreEqual(SECOND_GAME, selected.Game);
            Assert.AreEqual(FIRST_FILE, selected.Slot);
            Assert.AreEqual(DATA, File.ReadAllText(slot.Path));
            SDL_FlushEvent(SDL_EventType.SDL_EVENT_QUIT);

            static void Focus(PlayWindow target, SDL_EventType type)
            {
                var evt = new SDL_Event { window = new() { type = type, windowID = SDL_GetWindowID(target.Handle) } };
                Assert.IsTrue(SDL_PushEvent(&evt));
            }
        }
        finally
        {
            if (pad != null)
                SDL_CloseGamepad(pad);
            SDL_DetachVirtualJoystick(id);
            SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD);
        }
    }
}
