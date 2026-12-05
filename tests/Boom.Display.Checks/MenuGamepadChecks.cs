using Boom.Remake.Display;
using Boom.Remake.Engine;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;

namespace Boom.Display.Checks;

[TestClass]
[DoNotParallelize]
public sealed unsafe class MenuGamepadChecks
{
    [TestMethod]
    public void StickAndButtonsRespectWindowFocusAndKeyboardTakeover()
    {
        const int SIZE = 32;
        const string TITLE = "Menu input";
        using var window = new PlayWindow(TITLE, SIZE, SIZE, SDL_WindowFlags.SDL_WINDOW_HIDDEN);
        using var input = new MenuGamepads(window.Handle);
        using var virtualPad = new LevelGamepadChecks.VirtualPad();
        var id = virtualPad.Id;
        input.Read(new() { gdevice = new() { type = SDL_EventType.SDL_EVENT_GAMEPAD_ADDED, which = id } });
        var motion = new SDL_Event { gaxis = new() { type = SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION,
            which = id, axis = (byte)SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY, value = short.MaxValue } };
        Focus(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);
        Assert.IsNull(input.Read(motion));
        Focus(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED);
        Assert.AreEqual(MenuInput.Next, input.Read(motion));
        Assert.IsNull(input.Read(motion));
        Assert.AreEqual(MenuInput.Confirm, input.Read(new() { gbutton = new() { type = SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN,
            which = id, button = (byte)SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START } }));
        input.Read(new() { key = new() { type = SDL_EventType.SDL_EVENT_KEY_DOWN, windowID = SDL_GetWindowID(window.Handle) } });
        Assert.AreEqual(MenuControls.KEYBOARD, input.Controls);
        Assert.IsNull(input.Repeat());

        void Focus(SDL_EventType type) => input.Read(new() { window = new() { type = type, windowID = SDL_GetWindowID(window.Handle) } });
    }
}
