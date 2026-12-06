using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Display;

public sealed unsafe class PlayWindow : IDisposable
{
    public delegate T Draw<T>(SDL_Window* window, SDL_Renderer* renderer);
    public SDL_Window* Handle { get; private set; }
    public bool Closed { get; private set; }

    public static PlayWindow Resizable(string title, int width, int height) => new(title, width, height, SDL_WindowFlags.SDL_WINDOW_RESIZABLE);

    public PlayWindow(string title, int width, int height, SDL_WindowFlags flags)
    {
        if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO))
            throw new IOException(SDL_GetError());

        Handle = SDL_CreateWindow(title, width, height, flags);
        if (Handle == null)
        {
            var message = SDL_GetError();
            SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO);
            throw new IOException(message);
        }
    }

    public T Render<T>(string title, Draw<T> draw)
    {
        ObjectDisposedException.ThrowIf(Handle == null, this);
        if (!SDL_SetWindowTitle(Handle, title))
            throw new IOException(SDL_GetError());

        var renderer = SDL_CreateRenderer(Handle, (string?)null);
        if (renderer == null)
            throw new IOException(SDL_GetError());

        try { return draw(Handle, renderer); }
        finally { SDL_DestroyRenderer(renderer); }
    }

    public bool IsKeyPress(SDL_Event evt) => (SDL_EventType)evt.type == SDL_EventType.SDL_EVENT_KEY_DOWN
        && !evt.key.repeat && Handle != null && evt.key.windowID == SDL_GetWindowID(Handle);

    public static bool Quit(SDL_Event evt, PlayWindow? shared)
    {
        var type = (SDL_EventType)evt.type;
        var windowClose = type == SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED
            && shared != null && shared.Handle != null && evt.window.windowID == SDL_GetWindowID(shared.Handle);
        if (type != SDL_EventType.SDL_EVENT_QUIT && !windowClose)
            return false;

        if (shared != null)
            shared.Closed = true;
        return true;
    }

    public void Dispose()
    {
        if (Handle == null)
            return;

        SDL_DestroyWindow(Handle);
        Handle = null;
        SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_VIDEO);
    }
}
