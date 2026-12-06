using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Display;

public sealed unsafe class LevelGamepad : IDisposable
{
    private const int FIRST_DEVICE = 0, CENTER = 0;
    private const int DEAD_ZONE = 8000;
    private const int SINGLE_DEVICE = 1;
    private readonly SDL_Window* _window;
    private bool _ready;
    private readonly HashSet<SDL_GamepadButton> _pressed = [];
    private readonly Dictionary<SDL_JoystickID, nint> _devices = [];
    private SDL_Gamepad* _pad;
    private SDL_JoystickID? _active;
    private bool _focused;

    public LevelGamepad(SDL_Window* window)
    {
        _window = window;
        _focused = SDL_GetKeyboardFocus() == window;
        _ready = SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD);
        if (_ready)
            _FindPad();
    }

    private void _FindPad()
    {
        using var devices = SDL_GetGamepads();
        if (devices == null)
            return;

        Array.ForEach(Enumerable.Range(FIRST_DEVICE, devices.Count).ToArray(), i => _Open(devices[i]));
    }

    private void _Open(SDL_JoystickID id)
    {
        if (_devices.ContainsKey(id))
            return;

        var pad = SDL_OpenGamepad(id);
        if (pad == null)
            return;

        _devices.Add(id, (nint)pad);
        _SelectAvailable();
    }

    private void _SelectAvailable()
    {
        if (_active.HasValue)
            return;

        _pad = _devices.Count == SINGLE_DEVICE ? (SDL_Gamepad*)_devices.Values.First() : null;
    }

    private bool _Claim(SDL_JoystickID id)
    {
        if (_active.HasValue)
            return _active == id;

        if (!_devices.TryGetValue(id, out var handle))
            return false;

        _active = id;
        _pad = (SDL_Gamepad*)handle;
        return true;
    }

    public void Handle(SDL_Event evt)
    {
        if (!_ready)
            return;

        var type = (SDL_EventType)evt.type;
        if (type == SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST && evt.window.windowID == SDL_GetWindowID(_window))
        {
            _focused = false;
            _pressed.Clear();
        }
        else if (type == SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED && evt.window.windowID == SDL_GetWindowID(_window))
            _focused = true;
        else if (type == SDL_EventType.SDL_EVENT_GAMEPAD_ADDED)
            _Open(evt.gdevice.which);
        else if (type == SDL_EventType.SDL_EVENT_GAMEPAD_REMOVED && _devices.Remove(evt.gdevice.which, out var removed))
        {
            if (_active == evt.gdevice.which)
            {
                _active = null;
                _pressed.Clear();
            }

            SDL_CloseGamepad((SDL_Gamepad*)removed);
            _SelectAvailable();
        }
        else if (_focused && type == SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION && _Pushed(evt.gaxis))
            _Claim(evt.gaxis.which);
        else if (_focused && type == SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN && _Claim(evt.gbutton.which))
            _pressed.Add((SDL_GamepadButton)evt.gbutton.button);
    }

    private static bool _Pushed(SDL_GamepadAxisEvent motion) =>
        (SDL_GamepadAxis)motion.axis is SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX or SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY
            or SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTX or SDL_GamepadAxis.SDL_GAMEPAD_AXIS_RIGHTY
        && Math.Abs((int)motion.value) > DEAD_ZONE;

    public bool Used(SDL_Event evt)
    {
        var type = (SDL_EventType)evt.type;
        if (!_focused || _active is not {} active)
            return false;

        return type == SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN && evt.gbutton.which == active
            || type == SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION && evt.gaxis.which == active && _Pushed(evt.gaxis);
    }

    public bool Connected => _pad != null;
    public bool Held(SDL_GamepadButton button) => _pad != null && _focused && SDL_GetGamepadButton(_pad, button);
    public bool Pressed(SDL_GamepadButton button) => _pressed.Contains(button);
    public void FinishStep() => _pressed.Clear();

    public float Axis(SDL_GamepadAxis axis)
    {
        if (_pad == null || !_focused)
            return CENTER;

        var value = (int)SDL_GetGamepadAxis(_pad, axis);
        var span = value < CENTER ? -(int)short.MinValue : short.MaxValue;
        var magnitude = Math.Max(CENTER, Math.Abs(value) - DEAD_ZONE);
        return Math.Sign(value) * magnitude / (float)(span - DEAD_ZONE);
    }

    public void Dispose()
    {
        if (!_ready)
            return;

        _ready = false;
        Array.ForEach(_devices.Values.ToArray(), handle => SDL_CloseGamepad((SDL_Gamepad*)handle));
        _devices.Clear();
        _pad = null;
        _pressed.Clear();
        SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_GAMEPAD);
    }
}
