using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

public readonly record struct MenuSelection(string Game, string SaveKey, int SlotIndex)
{
    public int FileNumber => SlotIndex + CheckpointMenu.FIRST_FILE;
}

public static unsafe class CheckpointMenu
{
    internal const int FIRST_FILE = 1;
    private const int FIRST = 0, NEXT = 1, POLL_MS = 40;
    public const string TITLE = "Sonic Boom";
    private static readonly string[] NAMES = ["Rise of Lyric", "Shattered Crystal", "Fire & Ice"];

    public static MenuSelection? Run(PlayWindow window, LocalBundleReader bundle, string saves) =>
        window.Render<MenuSelection?>(TITLE, (_, renderer) =>
        {
            var slots = new MenuSaveSlots(saves, SaveSlotFiles.GameKeys);
            using var pads = new MenuGamepads(window.Handle);
            using var text = new MenuText(renderer, bundle);
            var menu = new TrilogyMenu();
            if (!SDL_SetRenderLogicalPresentation(renderer, FileCards.WIDTH, FileCards.HEIGHT, SDL_RendererLogicalPresentation.SDL_LOGICAL_PRESENTATION_LETTERBOX))
                throw new IOException(SDL_GetError());

            Draw();
            Enumerable.InfiniteSequence(FIRST, NEXT).First(_ => _Tick(window, pads, slots, ref menu, Draw));
            return menu.Page == MenuPage.Play ? new(NAMES[menu.Game], SaveSlotFiles.GameKeys[menu.Game], menu.Slot) : null;

            void Draw() => FileCards.Draw(renderer, text, menu, slots, NAMES, pads.Controls);
        });

    private static bool _Tick(PlayWindow window, MenuGamepads pads, MenuSaveSlots slots, ref TrilogyMenu menu, Action draw)
    {
        SDL_Event evt;
        var before = pads.Controls;
        var received = SDL_WaitEventTimeout(&evt, POLL_MS);
        var input = (received ? pads.Read(evt) ?? _Input(evt, window) : null) ?? pads.Repeat();
        if (input is {} action)
            menu = slots.Apply(menu, action, available: true);
        if (menu.Page is MenuPage.Play or MenuPage.Closed)
            return true;

        var repainted = received && (SDL_EventType)evt.type is SDL_EventType.SDL_EVENT_WINDOW_EXPOSED or SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED;
        if (input.HasValue || pads.Controls != before || repainted)
            draw();
        return false;
    }

    private static MenuInput? _Input(SDL_Event evt, PlayWindow window)
    {
        if (PlayWindow.Quit(evt, window))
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
