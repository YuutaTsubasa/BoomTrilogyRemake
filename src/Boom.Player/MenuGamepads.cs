using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;
using static SDL.SDL_GamepadButton;
using static SDL.SDL_GamepadButtonLabel;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuGamepads : IDisposable
{
    private const int FIRST = 0;
    private readonly Dictionary<SDL_JoystickID, nint> _handles = [];
    private readonly bool _ready;
    private SDL_JoystickID? _active;
    public MenuControls Controls { get; private set; } = MenuControls.KEYBOARD;

    public MenuGamepads()
    {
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
        if (type == SDL_EventType.SDL_EVENT_KEY_DOWN)
            _Keyboard();
        if (type == SDL_EventType.SDL_EVENT_GAMEPAD_ADDED && _ready)
            _Open(evt.gdevice.which);
        if (type == SDL_EventType.SDL_EVENT_GAMEPAD_REMOVED && _handles.Remove(evt.gdevice.which, out var removed))
        {
            SDL_CloseGamepad((SDL_Gamepad*)removed);
            if (_active == evt.gdevice.which)
                _Keyboard();
        }
        if (type != SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN || !_handles.TryGetValue(evt.gbutton.which, out var handle))
            return null;

        var button = (SDL_GamepadButton)evt.gbutton.button;
        var label = SDL_GetGamepadButtonLabel((SDL_Gamepad*)handle, button);
        MenuInput? action = label switch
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
        if (action.HasValue)
        {
            _active = evt.gbutton.which;
            Controls = SDL_GetGamepadButtonLabel((SDL_Gamepad*)handle, SDL_GAMEPAD_BUTTON_SOUTH) == SDL_GAMEPAD_BUTTON_LABEL_CROSS
                ? MenuControls.PLAY_STATION : MenuControls.GAMEPAD;
        }
        return action;
    }

    private void _Keyboard()
    {
        _active = null;
        Controls = MenuControls.KEYBOARD;
    }

    private void _Open(SDL_JoystickID id)
    {
        if (_handles.ContainsKey(id))
            return;

        var pad = SDL_OpenGamepad(id);
        if (pad == null)
            return;

        _handles.Add(id, (nint)pad);
    }

    public void Dispose()
    {
        Array.ForEach(_handles.Values.ToArray(), handle => SDL_CloseGamepad((SDL_Gamepad*)handle));
        _handles.Clear();
        if (!_ready)
            return;

        SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD);
    }
}
