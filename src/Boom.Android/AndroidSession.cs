using Boom.Remake.Display;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Android;

internal sealed unsafe class AndroidSession
{
    internal const string TITLE = "Boom Trilogy";
    private const int DEFAULT_WIDTH = 1280, DEFAULT_HEIGHT = 720, FRAME_MS = 16;
    private const int FIRST_TICK = 0, NEXT_TICK = 1;
    private const float CLEAR_RED = 0f, CLEAR_GREEN = 0.22f, CLEAR_BLUE = 0.56f, CLEAR_ALPHA = 1f;
    private static readonly SDL_FColor CLEAR_COLOR = new()
    {
        r = CLEAR_RED, g = CLEAR_GREEN, b = CLEAR_BLUE, a = CLEAR_ALPHA
    };
    private bool _suspended;

    public static void Run() => new AndroidSession()._Run();

    private void _Run()
    {
        using var window = new PlayWindow(TITLE, DEFAULT_WIDTH, DEFAULT_HEIGHT, SDL_WindowFlags.SDL_WINDOW_FULLSCREEN);
        using var gpu = new VulkanDevice(window.Handle);
        using var gamepad = new LevelGamepad(window.Handle);
        Enumerable.InfiniteSequence(FIRST_TICK, NEXT_TICK).First(_ => _Step(window, gpu, gamepad));
    }

    private bool _Step(PlayWindow window, VulkanDevice gpu, LevelGamepad gamepad)
    {
        if (_Drain(window, gamepad))
            return true;

        var presented = false;
        if (!_suspended)
            gpu.Present((commands, target, width, height) =>
            {
                gpu.RenderDepth(commands, target, width, height, CLEAR_COLOR, _ => { });
                presented = true;
            });
        gamepad.FinishStep();
        if (presented)
            return false;

        SDL_Event evt;
        return SDL_WaitEventTimeout(&evt, FRAME_MS) && _Handle(evt, window, gamepad);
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
