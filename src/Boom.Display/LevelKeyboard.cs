using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Display;

public sealed unsafe class LevelKeyboard
{
    private readonly SDL_Window* _window;
    private readonly HashSet<SDL_Scancode> _held = [];
    private readonly HashSet<SDL_Scancode> _pressed = [];
    private bool _focused;

    public LevelKeyboard(SDL_Window* window)
    {
        _window = window;
        _focused = SDL_GetKeyboardFocus() == window;
    }

    public void Handle(SDL_Event evt)
    {
        var type = (SDL_EventType)evt.type;
        var id = SDL_GetWindowID(_window);
        if (type == SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST && evt.window.windowID == id)
        {
            _focused = false;
            _held.Clear();
            _pressed.Clear();
        }
        else if (type == SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED && evt.window.windowID == id)
            _focused = true;
        else if (_focused && type == SDL_EventType.SDL_EVENT_KEY_DOWN && evt.key.windowID == id && _held.Add(evt.key.scancode) && !evt.key.repeat)
            _pressed.Add(evt.key.scancode);
        else if (type == SDL_EventType.SDL_EVENT_KEY_UP && evt.key.windowID == id)
            _held.Remove(evt.key.scancode);
    }

    public bool Used(SDL_Event evt) =>
        _focused && (SDL_EventType)evt.type == SDL_EventType.SDL_EVENT_KEY_DOWN && evt.key.windowID == SDL_GetWindowID(_window);

    public bool Held(SDL_Scancode key) => _focused && _held.Contains(key);
    public bool Pressed(SDL_Scancode key) => _pressed.Contains(key);
    public void FinishStep() => _pressed.Clear();
}
