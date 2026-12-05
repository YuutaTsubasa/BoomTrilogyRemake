using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

public static unsafe class BundledTrilogyMenu
{
    private const int FIRST = 0, NEXT = 1;
    private const string TITLE = "Sonic Boom";

    public static TrilogyMenu Run(PlayWindow window, LocalBundleReader bundle, string saves, TrilogyMenu? initial = null)
    {
        var menu = initial ?? new TrilogyMenu(FIRST, new int[TrilogyMenu.GAMES]);
        return window.Render(TITLE, (_, renderer) => _Run(window, renderer, bundle, saves, menu));
    }

    public static void Preview(PlayWindow window, LocalBundleReader bundle, string saves, TrilogyMenu menu, string png, TimeSpan time = default) =>
        window.Render(TITLE, (_, renderer) =>
        {
            using var scene = new MenuScene(renderer, bundle, saves);
            var widths = Enumerable.Range(FIRST, TrilogyMenu.GAMES).Select(i => MenuPainter.WIDTH * menu.PanelShare(i)).ToArray();
            scene.Advance(menu, widths, time);
            scene.Draw(menu, widths, png);
            return true;
        });

    private static TrilogyMenu _Run(PlayWindow window, SDL_Renderer* renderer, LocalBundleReader bundle, string saves, TrilogyMenu menu)
    {
        using var scene = new MenuScene(renderer, bundle, saves);
        using var pads = new MenuGamepads(window.Handle);
        using var loop = new MenuLoop(window, scene, pads, bundle, menu);
        Enumerable.InfiniteSequence(FIRST, NEXT).First(_ => loop.Tick());
        return loop.Menu;
    }

    internal static MenuInput? Input(SDL_Event evt, PlayWindow window)
    {
        var type = (SDL_EventType)evt.type;
        if (PlayWindow.Quit(evt, window) || type == SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED && evt.window.windowID == SDL_GetWindowID(window.Handle))
            return MenuInput.Close;

        if (!window.IsKeyPress(evt))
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
