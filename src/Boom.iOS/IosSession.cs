using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine.Touch;
using Foundation;
using ObjCRuntime;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.iOS;

[SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP006", Justification = "Run owns the bundle: its finally disposes it, and a session is used for one Run only.")]
internal sealed unsafe class IosSession
{
    private const string TITLE = "Boom Trilogy", METAL = "metal";
    private const string MOLTENVK_FRAMEWORK = "MoltenVK.framework", MOLTENVK_BINARY = "MoltenVK";
    private const int DEFAULT_WIDTH = 1280, DEFAULT_HEIGHT = 720, FRAME_MS = 16;
    private const int FIRST_TICK = 0, NEXT_TICK = 1, NONE = 0, PENDING = 1;
    private const byte WAITING_RED = 0, WAITING_GREEN = 56, WAITING_BLUE = 143;
    private const byte READY_RED = 0, READY_GREEN = 107, READY_BLUE = 92, CLEAR_ALPHA = byte.MaxValue;
    private static readonly SDL_FColor WAITING_COLOR = _Color(WAITING_RED, WAITING_GREEN, WAITING_BLUE);
    private static readonly SDL_FColor READY_COLOR = _Color(READY_RED, READY_GREEN, READY_BLUE);
    private readonly string _bundlePath;
    private readonly IosDocumentPicker _picker;
    private LocalBundleReader? _bundle;
    private bool _suspended;
    private int _reloadPending;

    private IosSession(string bundlePath)
    {
        _bundlePath = bundlePath;
        _picker = new(_bundlePath, () => Volatile.Write(ref _reloadPending, PENDING));
    }

    public static void Run()
    {
        var dataDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var bundlePath = Path.Combine(dataDirectory, LocalBundleReader.DEFAULT_FILE);
        new IosSession(bundlePath)._Run();
    }

    private void _Run()
    {
        try
        {
            _TryLoadExisting();
            _ConfigureMoltenVk();
            using var window = new PlayWindow(TITLE, DEFAULT_WIDTH, DEFAULT_HEIGHT, SDL_WindowFlags.SDL_WINDOW_FULLSCREEN);
            using var gamepad = new LevelGamepad(window.Handle);
            var touch = new TouchPad(TouchPadLayout.Landscape);
            _SyncAspectRatio(window, touch);
            using var gpu = _TryCreateVulkan(window);
            if (gpu != null)
            {
                Enumerable.InfiniteSequence(FIRST_TICK, NEXT_TICK).First(_ => _StepVulkan(window, gpu, gamepad, touch));
                return;
            }

            SDL_SetHintWithPriority(SDL_HINT_RENDER_DRIVER, METAL, SDL_HintPriority.SDL_HINT_OVERRIDE);
            window.Render(TITLE, (_, renderer) =>
            {
                Enumerable.InfiniteSequence(FIRST_TICK, NEXT_TICK).First(_ => _StepMetal(window, renderer, gamepad, touch));
                return true;
            });
        }
        finally
        {
            _bundle?.Dispose();
            _bundle = null;
        }
    }

    private static void _ConfigureMoltenVk()
    {
        var frameworks = NSBundle.MainBundle.PrivateFrameworksPath;
        if (string.IsNullOrEmpty(frameworks))
            return;

        var moltenVkPath = Path.Combine(frameworks, MOLTENVK_FRAMEWORK, MOLTENVK_BINARY);
        if (!File.Exists(moltenVkPath))
            return;

        SDL_SetHintWithPriority(SDL_HINT_VULKAN_LIBRARY, moltenVkPath, SDL_HintPriority.SDL_HINT_OVERRIDE);
    }

    private static VulkanDevice? _TryCreateVulkan(PlayWindow window)
    {
        if (Runtime.Arch != Arch.SIMULATOR)
            return new VulkanDevice(window.Handle);

        try
        {
            return new VulkanDevice(window.Handle);
        }
        catch (Exception error) when (error is IOException or InvalidOperationException)
        {
            Console.Error.WriteLine($"VulkanDevice unavailable on iOS Simulator ({error.Message}); falling back to SDL Metal renderer.");
            return null;
        }
    }

    private static SDL_FColor _Color(byte red, byte green, byte blue) => new()
    {
        r = red / (float)byte.MaxValue,
        g = green / (float)byte.MaxValue,
        b = blue / (float)byte.MaxValue,
        a = CLEAR_ALPHA / (float)byte.MaxValue
    };

    private void _TryLoadExisting()
    {
        if (!File.Exists(_bundlePath))
            return;

        IosDocumentPicker.ExcludeFromBackup(_bundlePath);
        _TryOpenBundle();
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

    private bool _PrepareStep(PlayWindow window, LevelGamepad gamepad, TouchPad touch)
    {
        if (Interlocked.Exchange(ref _reloadPending, NONE) == PENDING)
            _TryOpenBundle();

        if (_Drain(window, gamepad, touch))
            return true;

        var requestedImport = _bundle == null && gamepad.Pressed(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH)
            || gamepad.Pressed(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_BACK);
        if (requestedImport)
            _picker.RequestImport();

        return false;
    }

    private bool _StepVulkan(PlayWindow window, VulkanDevice gpu, LevelGamepad gamepad, TouchPad touch)
    {
        if (_PrepareStep(window, gamepad, touch))
            return true;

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

    private bool _StepMetal(PlayWindow window, SDL_Renderer* renderer, LevelGamepad gamepad, TouchPad touch)
    {
        if (_PrepareStep(window, gamepad, touch))
            return true;

        if (!_suspended)
            _DrawMetal(renderer, _bundle != null);

        gamepad.FinishStep();
        touch.FinishStep();
        SDL_Event evt;
        return SDL_WaitEventTimeout(&evt, FRAME_MS) && _Handle(evt, window, gamepad, touch);
    }

    private static void _DrawMetal(SDL_Renderer* renderer, bool ready)
    {
        var red = ready ? READY_RED : WAITING_RED;
        var green = ready ? READY_GREEN : WAITING_GREEN;
        var blue = ready ? READY_BLUE : WAITING_BLUE;
        if (!SDL_SetRenderDrawColor(renderer, red, green, blue, CLEAR_ALPHA)
            || !SDL_RenderClear(renderer) || !SDL_RenderPresent(renderer))
            throw new IOException(SDL_GetError());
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
            _picker.RequestImport();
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
