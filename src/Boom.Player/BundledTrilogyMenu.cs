using System.Diagnostics;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

public static unsafe class BundledTrilogyMenu
{
    private const int FIRST = 0, NEXT = 1, MOVING_MS = 15, IDLE_MS = 65;
    private const float EASE = 12, SNAP = .35f, FULL = 1;
    private const string TITLE = "Sonic Boom", MUSIC = ".music.title";
    private const string EVENT = ".event";

    public static TrilogyMenu Run(PlayWindow window, LocalBundleReader bundle, string saves, TrilogyMenu? initial = null)
    {
        var menu = initial ?? new TrilogyMenu(FIRST, new int[TrilogyMenu.GAMES]);
        return window.Render(TITLE, (_, renderer) => _Run(window, renderer, bundle, saves, menu));
    }

    public static void Preview(PlayWindow window, LocalBundleReader bundle, string saves, TrilogyMenu menu, string png) =>
        window.Render(TITLE, (_, renderer) =>
        {
            using var scene = new MenuScene(renderer, bundle, saves);
            var widths = Enumerable.Range(FIRST, TrilogyMenu.GAMES).Select(i => MenuPainter.WIDTH * menu.PanelShare(i)).ToArray();
            scene.Draw(menu, widths, png);
            return true;
        });

    private static TrilogyMenu _Run(PlayWindow window, SDL_Renderer* renderer, LocalBundleReader bundle, string saves, TrilogyMenu menu)
    {
        using var scene = new MenuScene(renderer, bundle, saves);
        using var pads = new MenuGamepads(window.Handle);
        var indices = Enumerable.Range(FIRST, TrilogyMenu.GAMES).ToArray();
        MediaVoice? music = null;
        try
        {
            var widths = Array.ConvertAll(indices, Target);
            var clock = Stopwatch.StartNew();
            var redraw = true;
            SetMusic();
            Enumerable.InfiniteSequence(FIRST, NEXT).First(_ => Tick());
            return menu;

            float Target(int i) => MenuPainter.WIDTH * menu.PanelShare(i);

            bool Tick()
            {
                var blend = FULL - MathF.Exp(-EASE * (float)clock.Elapsed.TotalSeconds);
                clock.Restart();
                var moving = false;
                Array.ForEach(indices, i =>
                {
                    var target = Target(i);
                    if (widths[i] == target)
                        return;

                    widths[i] = float.Lerp(widths[i], target, blend);
                    if (Math.Abs(widths[i] - target) < SNAP)
                        widths[i] = target;
                    moving = moving || widths[i] != target;
                    redraw = true;
                });
                if (redraw)
                {
                    scene.Draw(menu, widths);
                    redraw = false;
                }
                music?.Finished();
                SDL_Event evt = default;
                var received = SDL_WaitEventTimeout(&evt, moving ? MOVING_MS : IDLE_MS);

                var type = (SDL_EventType)evt.type;
                if (type is SDL_EventType.SDL_EVENT_WINDOW_EXPOSED or SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED)
                    redraw = true;
                var input = (received ? pads.Read(evt) ?? _Input(evt, window) : null) ?? pads.Repeat();
                if (scene.Controls != pads.Controls)
                {
                    scene.Controls = pads.Controls;
                    redraw = true;
                }
                if (!input.HasValue)
                    return false;

                var previous = menu;
                menu = scene.Apply(menu, input.Value);
                if (menu.Page is MenuPage.Closed or MenuPage.Play)
                    return true;

                redraw = true;
                if (menu.Game != previous.Game)
                    SetMusic();
                return false;
            }
        }
        finally { music?.Dispose(); }

        void SetMusic()
        {
            music?.Dispose();
            music = null;
            if (!scene.Available(menu.Game))
                return;

            var title = MenuGame.ALL[menu.Game].Id + MUSIC;
            if (bundle.TryReadSoundEvent(title + EVENT, out var sound))
                music = new(sound.Wave, sound.Event.Mode);
            else if (bundle.TryRead(title, out var bytes))
                music = new(PcmWaveReader.Read(bytes), PcmEventMode.Repeat);
        }
    }

    private static MenuInput? _Input(SDL_Event evt, PlayWindow window)
    {
        var type = (SDL_EventType)evt.type;
        if (PlayWindow.Quit(evt, window) || type == SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED && evt.window.windowID == SDL_GetWindowID(window.Handle))
            return MenuInput.Close;

        if (type != SDL_EventType.SDL_EVENT_KEY_DOWN || evt.key.repeat)
            return null;

        return evt.key.scancode switch
        {
            SDL_Scancode.SDL_SCANCODE_LEFT or SDL_Scancode.SDL_SCANCODE_UP => MenuInput.Previous,
            SDL_Scancode.SDL_SCANCODE_RIGHT or SDL_Scancode.SDL_SCANCODE_DOWN => MenuInput.Next,
            SDL_Scancode.SDL_SCANCODE_RETURN or SDL_Scancode.SDL_SCANCODE_SPACE => MenuInput.Confirm,
            SDL_Scancode.SDL_SCANCODE_ESCAPE => MenuInput.Back,
            SDL_Scancode.SDL_SCANCODE_Y => MenuInput.Delete,
            _ => null
        };
    }
}
