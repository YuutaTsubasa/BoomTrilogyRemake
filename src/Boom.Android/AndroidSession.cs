using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine.Touch;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Android;

[SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP006", Justification = "Run owns the bundle: its finally disposes it, and a session is used for one Run only.")]
internal sealed unsafe class AndroidSession(string bundlePath, Action requestImport, Action<string> notify)
{
    internal const string TITLE = "Boom Trilogy", READY_MESSAGE = "Local asset bundle ready.";
    private const int DEFAULT_WIDTH = 1280, DEFAULT_HEIGHT = 720, FRAME_MS = 16;
    private const int FIRST_TICK = 0, NEXT_TICK = 1, NONE = 0, PENDING = 1;
    private const string PROMPT_MESSAGE = "Tap screen or press A to import a .boomassets bundle.";
    private const float WAITING_RED = 0f, WAITING_GREEN = 0.22f, WAITING_BLUE = 0.56f;
    private const float READY_RED = 0f, READY_GREEN = 0.42f, READY_BLUE = 0.36f, FULL_ALPHA = 1f;
    private static readonly SDL_FColor WAITING_COLOR = new()
    {
        r = WAITING_RED, g = WAITING_GREEN, b = WAITING_BLUE, a = FULL_ALPHA
    };
    private static readonly SDL_FColor READY_COLOR = new()
    {
        r = READY_RED, g = READY_GREEN, b = READY_BLUE, a = FULL_ALPHA
    };
    private readonly string _bundlePath = bundlePath;
    private readonly Action _requestImport = requestImport;
    private readonly Action<string> _notify = notify;
    private LocalBundleReader? _bundle;
    private bool _suspended;
    private int _reloadPending;

    public void NotifyImported() => Volatile.Write(ref _reloadPending, PENDING);

    public void Run()
    {
        try
        {
            _TryLoadExisting();
            using var window = new PlayWindow(TITLE, DEFAULT_WIDTH, DEFAULT_HEIGHT, SDL_WindowFlags.SDL_WINDOW_FULLSCREEN);
            using var gpu = new VulkanDevice(window.Handle);
            using var gamepad = new LevelGamepad(window.Handle);
            var touch = new TouchPad(TouchPadLayout.Landscape);
            _SyncAspectRatio(window, touch);
            Enumerable.InfiniteSequence(FIRST_TICK, NEXT_TICK).First(_ => _Step(window, gpu, gamepad, touch));
        }
        finally
        {
            _bundle?.Dispose();
            _bundle = null;
        }
    }

    private void _TryLoadExisting()
    {
        if (!File.Exists(_bundlePath))
        {
            _notify(PROMPT_MESSAGE);
            return;
        }

        if (_TryOpenBundle())
            _notify(READY_MESSAGE);
        else
            _notify(PROMPT_MESSAGE);
    }

    private bool _TryOpenBundle()
    {
        try
        {
            var opened = new LocalBundleReader(_bundlePath);
            _bundle?.Dispose();
            _bundle = opened;
            return true;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private bool _Step(PlayWindow window, VulkanDevice gpu, LevelGamepad gamepad, TouchPad touch)
    {
        if (Interlocked.Exchange(ref _reloadPending, NONE) == PENDING)
            _TryOpenBundle();
        if (_Drain(window, gamepad, touch))
            return true;

        var requestedImport = _bundle == null && gamepad.Pressed(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH)
            || gamepad.Pressed(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_BACK);
        if (requestedImport)
            _requestImport();

        var color = _bundle != null ? READY_COLOR : WAITING_COLOR;
        var presented = false;
        if (!_suspended)
            gpu.Present((commands, target, width, height) =>
            {
                gpu.RenderDepth(commands, target, width, height, color, _ => { });
                presented = true;
            });
        gamepad.FinishStep();
        touch.FinishStep();
        if (presented)
            return false;

        SDL_Event evt;
        return SDL_WaitEventTimeout(&evt, FRAME_MS) && _Handle(evt, window, gamepad, touch);
    }

    private bool _Drain(PlayWindow window, LevelGamepad gamepad, TouchPad touch)
    {
        var quit = false;
        Enumerable.InfiniteSequence(FIRST_TICK, NEXT_TICK).First(_ =>
        {
            SDL_Event evt;
            if (!SDL_PollEvent(&evt))
                return true;

            quit = _Handle(evt, window, gamepad, touch);
            return quit;
        });
        return quit;
    }

    private bool _Handle(SDL_Event evt, PlayWindow window, LevelGamepad gamepad, TouchPad touch)
    {
        gamepad.Handle(evt);
        var type = (SDL_EventType)evt.type;
        if (PlayWindow.Quit(evt, window) || type == SDL_EventType.SDL_EVENT_TERMINATING)
            return true;

        if (type is SDL_EventType.SDL_EVENT_FINGER_DOWN or SDL_EventType.SDL_EVENT_FINGER_MOTION
            or SDL_EventType.SDL_EVENT_FINGER_UP or SDL_EventType.SDL_EVENT_FINGER_CANCELED)
            _HandleTouch(evt, type, touch);
        else
            _HandleLifecycle(evt, type, window, touch);

        return false;
    }

    private void _HandleTouch(SDL_Event evt, SDL_EventType type, TouchPad touch)
    {
        if (type == SDL_EventType.SDL_EVENT_FINGER_DOWN && _bundle == null)
        {
            _requestImport();
            return;
        }

        var finger = unchecked((long)(ulong)evt.tfinger.fingerID);
        if (type == SDL_EventType.SDL_EVENT_FINGER_DOWN)
            touch.Down(finger, new(evt.tfinger.x, evt.tfinger.y));
        else if (type == SDL_EventType.SDL_EVENT_FINGER_MOTION)
            touch.Move(finger, new(evt.tfinger.x, evt.tfinger.y));
        else if (type == SDL_EventType.SDL_EVENT_FINGER_UP)
            touch.Up(finger);
        else if (type == SDL_EventType.SDL_EVENT_FINGER_CANCELED)
            touch.Cancel(finger);
    }

    private void _HandleLifecycle(SDL_Event evt, SDL_EventType type, PlayWindow window, TouchPad touch)
    {
        if (type is SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED or SDL_EventType.SDL_EVENT_WINDOW_RESIZED
            && evt.window.windowID == SDL_GetWindowID(window.Handle))
        {
            _SyncAspectRatio(window, touch);
            return;
        }

        if (type is SDL_EventType.SDL_EVENT_WILL_ENTER_BACKGROUND or SDL_EventType.SDL_EVENT_DID_ENTER_BACKGROUND)
        {
            _suspended = true;
            touch.Reset();
            return;
        }

        if (type is not (SDL_EventType.SDL_EVENT_WILL_ENTER_FOREGROUND or SDL_EventType.SDL_EVENT_DID_ENTER_FOREGROUND))
            return;

        _suspended = false;
    }

    private static void _SyncAspectRatio(PlayWindow window, TouchPad touch)
    {
        int width, height;
        if (!SDL_GetWindowSizeInPixels(window.Handle, &width, &height) || width <= NONE || height <= NONE)
            return;

        touch.SetAspectRatio(width / (float)height);
    }
}
