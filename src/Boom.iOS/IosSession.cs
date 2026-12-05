using Boom.Remake.Display;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.iOS;

internal sealed unsafe class IosSession
{
    private const string TITLE = "Boom Trilogy", METAL = "metal";
    private const int DEFAULT_WIDTH = 1280, DEFAULT_HEIGHT = 720, FRAME_MS = 16;
    private const int FIRST_TICK = 0, NEXT_TICK = 1;
    private const byte CLEAR_RED = 0, CLEAR_GREEN = 56, CLEAR_BLUE = 143, CLEAR_ALPHA = byte.MaxValue;
    private bool _suspended;

    public static void Run() => new IosSession()._Run();

    private void _Run()
    {
        SDL_SetHintWithPriority(SDL_HINT_RENDER_DRIVER, METAL, SDL_HintPriority.SDL_HINT_OVERRIDE);
        using var window = new PlayWindow(TITLE, DEFAULT_WIDTH, DEFAULT_HEIGHT, SDL_WindowFlags.SDL_WINDOW_FULLSCREEN);
        using var gamepad = new LevelGamepad(window.Handle);
        window.Render(TITLE, (_, renderer) =>
        {
            Enumerable.InfiniteSequence(FIRST_TICK, NEXT_TICK).First(_ => _Step(window, renderer, gamepad));
            return true;
        });
    }

    private bool _Step(PlayWindow window, SDL_Renderer* renderer, LevelGamepad gamepad)
    {
        if (_Drain(window, gamepad))
            return true;

        if (!_suspended)
            _Draw(renderer);
        gamepad.FinishStep();
        SDL_Event evt;
        return SDL_WaitEventTimeout(&evt, FRAME_MS) && _Handle(evt, window, gamepad);
    }

    private static void _Draw(SDL_Renderer* renderer)
    {
        if (!SDL_SetRenderDrawColor(renderer, CLEAR_RED, CLEAR_GREEN, CLEAR_BLUE, CLEAR_ALPHA)
            || !SDL_RenderClear(renderer) || !SDL_RenderPresent(renderer))
            throw new IOException(SDL_GetError());
    }

    private bool _Drain(PlayWindow window, LevelGamepad gamepad)
    {
        var quit = false;
        Enumerable.InfiniteSequence(FIRST_TICK, NEXT_TICK).First(_ =>
        {
            SDL_Event evt;
            if (!SDL_PollEvent(&evt))
                return true;

            quit = _Handle(evt, window, gamepad);
            return quit;
        });
        return quit;
    }

    private bool _Handle(SDL_Event evt, PlayWindow window, LevelGamepad gamepad)
    {
        gamepad.Handle(evt);
        var type = (SDL_EventType)evt.type;
        if (PlayWindow.Quit(evt, window) || type == SDL_EventType.SDL_EVENT_TERMINATING)
            return true;

        if (type is SDL_EventType.SDL_EVENT_WILL_ENTER_BACKGROUND or SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND)
            _suspended = true;
        else if (type is SDL_EventType.SDL_EVENT_WILL_ENTER_FOREGROUND or SDL_EventType.SDL_EVENT_DID_ENTER_FOREGROUND)
            _suspended = false;
        return false;
    }
}
