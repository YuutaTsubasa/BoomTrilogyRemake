using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;
using static SDL.SDL_EventType;
using static SDL.SDL_Scancode;

namespace Boom.Display.Checks;

public sealed unsafe partial class BundleMediaChecks
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void MenuHandsOffAnEmptySecondFileWithTheKeyboardOrGamepad(bool controller)
    {
        const int CRYSTAL = 1, SECOND_SLOT = 1;
        const string TITLE = "Shattered Crystal";
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var bundle = new LocalBundleReader(_Bundle());
        using var window = PlayWindow.Resizable(TITLE, WIDTH, HEIGHT);
        Assert.IsTrue(SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD));
        try
        {
            using var pad = new LevelGamepadChecks.VirtualPad();
            Push(new() { window = new() { type = SDL_EVENT_WINDOW_FOCUS_GAINED, windowID = SDL_GetWindowID(window.Handle) } });
            if (controller)
            {
                Push(new() { gaxis = new() { type = SDL_EVENT_GAMEPAD_AXIS_MOTION, which = pad.Id,
                    axis = (byte)SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX, value = short.MaxValue } });
                Button(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START);
                Button(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START);
                Button(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT);
                Button(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START);
                Button(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT);
                Button(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START);
            }
            else
            {
                SDL_Scancode[] keys = [SDL_SCANCODE_RIGHT, SDL_SCANCODE_RETURN, SDL_SCANCODE_RETURN, SDL_SCANCODE_RIGHT,
                    SDL_SCANCODE_RETURN, SDL_SCANCODE_RIGHT, SDL_SCANCODE_RETURN];
                Array.ForEach(keys, key => Push(new() { key = new() { type = SDL_EVENT_KEY_DOWN, windowID = SDL_GetWindowID(window.Handle), scancode = key } }));
            }

            Push(new() { type = (uint)SDL_EVENT_QUIT });
            var result = BundledTrilogyMenu.Run(window, bundle, _directory.FullName);
            Assert.AreEqual(MenuPage.Play, result.Page);
            Assert.AreEqual(CRYSTAL, result.Game);
            Assert.AreEqual(SECOND_SLOT, result.Slot);

            void Button(SDL_GamepadButton button) => Push(new() { gbutton = new() { type = SDL_EVENT_GAMEPAD_BUTTON_DOWN, which = pad.Id, button = (byte)button } });
        }
        finally { SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD); }

        static void Push(SDL_Event evt) => Assert.IsTrue(SDL_PushEvent(&evt));
    }
}
