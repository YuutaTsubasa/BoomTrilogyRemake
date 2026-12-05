using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;
using static SDL.SDL_GamepadButton;
using static SDL.SDL_GamepadButtonLabel;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuGamepads : IDisposable
{
    private readonly record struct Pad(nint Handle, MenuStick Stick);
    private const int FIRST = 0;
    private readonly Dictionary<SDL_JoystickID, Pad> _pads = [];
    private readonly bool _ready;
    private readonly SDL_WindowID _windowId;
    private bool _focused;
    private SDL_JoystickID? _active;
    public MenuControls Controls { get; private set; } = MenuControls.KEYBOARD;

    public MenuGamepads(SDL_Window* window)
    {
        _windowId = SDL_GetWindowID(window);
        _focused = SDL_GetKeyboardFocus() == window;
        _ready = SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD);
        if (!_ready)
            return;

        using var devices = SDL_GetGamepads();
        if (devices is null)
            return;

        Array.ForEach(Enumerable.Range(FIRST, devices.Count).ToArray(), i => _Open(devices[i]));
    }

    public MenuInput? Read(SDL_Event evt)
    {
        var type = (SDL_EventType)evt.type;
        _Focus(type, evt);
        _Devices(type, evt);
        if (!_focused)
            return null;

        if (type == SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION && _pads.TryGetValue(evt.gaxis.which, out var axisPad))
            return _Axis(evt, axisPad);

        if (type != SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN || !_pads.TryGetValue(evt.gbutton.which, out var pad))
            return null;

        var button = (SDL_GamepadButton)evt.gbutton.button;
        var action = _Action(SDL_GetGamepadButtonLabel((SDL_Gamepad*)pad.Handle, button), button);
        if (action.HasValue)
        {
            pad.Stick.Suspend();
            _Activate(evt.gbutton.which, pad);
        }

        return action;
    }

    private void _Focus(SDL_EventType type, SDL_Event evt)
    {
        if (type == SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST && evt.window.windowID == _windowId)
        {
            _focused = false;
            _Keyboard();
            Array.ForEach(_pads.Values.ToArray(), pad => pad.Stick.Reset());
        }
        else if (type == SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED && evt.window.windowID == _windowId)
            _focused = true;
        else if (type == SDL_EventType.SDL_EVENT_KEY_DOWN && !evt.key.repeat && evt.key.windowID == _windowId)
            _Keyboard();
    }

    private void _Devices(SDL_EventType type, SDL_Event evt)
    {
        if (type == SDL_EventType.SDL_EVENT_GAMEPAD_ADDED && _ready)
            _Open(evt.gdevice.which);
        if (type != SDL_EventType.SDL_EVENT_GAMEPAD_REMOVED || !_pads.Remove(evt.gdevice.which, out var removed))
            return;

        SDL_CloseGamepad((SDL_Gamepad*)removed.Handle);
        if (_active != evt.gdevice.which)
            return;

        _Keyboard();
    }

    private MenuInput? _Axis(SDL_Event evt, Pad axisPad)
    {
        var move = (SDL_GamepadAxis)evt.gaxis.axis switch
        {
            SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX => axisPad.Stick.Move(evt.gaxis.value, SDL_GetTicks()),
            SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY => axisPad.Stick.MoveVertical(evt.gaxis.value, SDL_GetTicks()),
            _ => null
        };
        if (move == null)
            return null;

        _Activate(evt.gaxis.which, axisPad);
        return move;
    }

    private static MenuInput? _Action(SDL_GamepadButtonLabel label, SDL_GamepadButton button) => label switch
    {
        SDL_GAMEPAD_BUTTON_LABEL_A or SDL_GAMEPAD_BUTTON_LABEL_CROSS => MenuInput.Confirm,
        SDL_GAMEPAD_BUTTON_LABEL_B or SDL_GAMEPAD_BUTTON_LABEL_CIRCLE => MenuInput.Back,
        SDL_GAMEPAD_BUTTON_LABEL_Y or SDL_GAMEPAD_BUTTON_LABEL_TRIANGLE => MenuInput.Delete,
        SDL_GAMEPAD_BUTTON_LABEL_X or SDL_GAMEPAD_BUTTON_LABEL_SQUARE => null,
        _ => button switch
        {
            SDL_GAMEPAD_BUTTON_DPAD_LEFT or SDL_GAMEPAD_BUTTON_DPAD_UP => MenuInput.Previous,
            SDL_GAMEPAD_BUTTON_DPAD_RIGHT or SDL_GAMEPAD_BUTTON_DPAD_DOWN => MenuInput.Next,
            SDL_GAMEPAD_BUTTON_START or SDL_GAMEPAD_BUTTON_SOUTH => MenuInput.Confirm,
            SDL_GAMEPAD_BUTTON_EAST => MenuInput.Back,
            SDL_GAMEPAD_BUTTON_NORTH => MenuInput.Delete,
            _ => null
        }
    };

    public MenuInput? Repeat() => _active is {} id ? _pads[id].Stick.Repeat(SDL_GetTicks()) : null;

    private void _Activate(SDL_JoystickID id, Pad pad)
    {
        if (_active is {} previous && previous != id)
            _pads[previous].Stick.Suspend();
        _active = id;
        Controls = SDL_GetGamepadButtonLabel((SDL_Gamepad*)pad.Handle, SDL_GAMEPAD_BUTTON_SOUTH) == SDL_GAMEPAD_BUTTON_LABEL_CROSS
            ? MenuControls.PLAY_STATION : MenuControls.GAMEPAD;
    }

    private void _Keyboard()
    {
        if (_active is {} id && _pads.TryGetValue(id, out var pad))
            pad.Stick.Suspend();
        _active = null;
        Controls = MenuControls.KEYBOARD;
    }

    private void _Open(SDL_JoystickID id)
    {
        if (_pads.ContainsKey(id))
            return;

        var pad = SDL_OpenGamepad(id);
        if (pad == null)
            return;

        _pads.Add(id, new((nint)pad, new()));
    }

    public void Dispose()
    {
        Array.ForEach(_pads.Values.ToArray(), pad => SDL_CloseGamepad((SDL_Gamepad*)pad.Handle));
        _pads.Clear();
        if (!_ready)
            return;

        SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD);
    }
}
