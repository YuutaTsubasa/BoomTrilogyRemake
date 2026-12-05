using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal static unsafe class FileCards
{
    public const int WIDTH = 640, HEIGHT = 360;
    private const int FIRST = 0, MARGIN = 22, GAP = 10, COUNT = TrilogyMenu.FILES;
    private const float HALF = .5f, TOP = 122, CARD_HEIGHT = 110, STRIPE = 3, NAME_Y = 145, DETAIL_Y = 184;
    private const float CARD_WIDTH = (WIDTH - MARGIN - MARGIN - GAP * (COUNT - CheckpointMenu.FIRST_FILE)) / (float)COUNT;
    private const float HEADING_Y = 55, HEADING_SIZE = 30, CARD_SIZE = 20, SMALL = 13, FOOT_Y = 305, MESSAGE_Y = 263;
    private const byte OPAQUE = byte.MaxValue;
    private static readonly SDL_Color BACK = new() { r = 13, g = 22, b = 36, a = OPAQUE },
        PANEL = new() { r = 29, g = 44, b = 65, a = OPAQUE }, FOCUS = new() { r = 41, g = 72, b = 94, a = OPAQUE },
        ACCENT = new() { r = 104, g = 222, b = 213, a = OPAQUE };
    private const string PROGRESS = "{0}%  {1}", FILE = "File {0}", HINTS = "{0}  Move     {1}  Select     {2}  Back", ARCHIVE = "     {0}  Archive";
    private const string LIBRARY = "Choose a game", FILES = "Choose a save file", START = "Start a new file?", DELETE = "Archive this file?",
        CONFIRM_DELETE = "Confirm archive?", EMPTY = "New game", USED = "Continue", YES = "Yes", NO = "No";

    public static void Draw(SDL_Renderer* renderer, MenuText text, TrilogyMenu menu, MenuSaveSlots saves, string[] names, MenuControls controls)
    {
        _Color(renderer, BACK);
        SDL_RenderClear(renderer);
        var files = menu.Page == MenuPage.Slots;
        var choices = menu.Question != FileQuestion.None;
        _Label(renderer, text, _Header(menu, names), WIDTH * HALF, HEADING_Y, HEADING_SIZE, WIDTH);
        _Cards(renderer, text, menu, saves, names, files, choices);
        if (saves.Message is {} message)
            _Label(renderer, text, message, WIDTH * HALF, MESSAGE_Y, SMALL, WIDTH);
        var hints = string.Format(HINTS, controls.Move, controls.Confirm, controls.Back);
        if (files && !choices && saves.Occupied[menu.Game][menu.Slot])
            hints += string.Format(ARCHIVE, controls.Delete);
        _Label(renderer, text, hints, WIDTH * HALF, FOOT_Y, SMALL, WIDTH - MARGIN);
        if (!SDL_RenderPresent(renderer))
            throw new IOException(SDL_GetError());
    }

    private static string _Header(TrilogyMenu menu, string[] names) => menu.Question switch
    {
        FileQuestion.StartNew => START, FileQuestion.Delete => DELETE, FileQuestion.ConfirmDeletion => CONFIRM_DELETE,
        _ => menu.Page == MenuPage.Library ? LIBRARY : names[menu.Game]
    };

    private static void _Cards(SDL_Renderer* renderer, MenuText text, TrilogyMenu menu, MenuSaveSlots saves, string[] names, bool files, bool choices)
    {
        if (choices)
        {
            _Card(renderer, text, NO, string.Empty, WIDTH * HALF - CARD_WIDTH - GAP * HALF, !menu.Yes);
            _Card(renderer, text, YES, string.Empty, WIDTH * HALF + GAP * HALF, menu.Yes);
        }
        else if (menu.Page == MenuPage.Title)
            _Card(renderer, text, FILES, names[menu.Game], (WIDTH - CARD_WIDTH) * HALF, true);
        else
            Array.ForEach(Enumerable.Range(FIRST, COUNT).ToArray(), index =>
                _Card(renderer, text, files ? string.Format(FILE, index + CheckpointMenu.FIRST_FILE) : names[index], files ? _Caption(saves, menu.Game, index) : string.Empty,
                    MARGIN + index * (CARD_WIDTH + GAP), index == (files ? menu.Slot : menu.Game)));
    }

    private static string _Caption(MenuSaveSlots saves, int game, int index)
    {
        var progress = saves.Progress[game][index];
        var detail = progress?.Percent is {} percent ? string.Format(PROGRESS, percent, progress?.Level) : progress?.Level;
        return saves.Occupied[game][index] ? detail ?? USED : EMPTY;
    }

    private static void _Card(SDL_Renderer* renderer, MenuText text, string title, string detail, float left, bool selected)
    {
        var box = new SDL_FRect { x = left, y = TOP, w = CARD_WIDTH, h = CARD_HEIGHT };
        _Color(renderer, selected ? FOCUS : PANEL);
        SDL_RenderFillRect(renderer, &box);
        if (selected)
        {
            box.h = STRIPE;
            _Color(renderer, ACCENT);
            SDL_RenderFillRect(renderer, &box);
        }

        _Label(renderer, text, title, left + CARD_WIDTH * HALF, NAME_Y, CARD_SIZE, CARD_WIDTH - GAP);
        _Label(renderer, text, detail, left + CARD_WIDTH * HALF, DETAIL_Y, SMALL, CARD_WIDTH - GAP);
    }

    private static void _Label(SDL_Renderer* renderer, MenuText text, string value, float x, float y, float size, float width)
    {
        SDL_SetRenderDrawColor(renderer, OPAQUE, OPAQUE, OPAQUE, OPAQUE);
        text.Draw(value, x, y, size, width);
    }

    private static void _Color(SDL_Renderer* renderer, SDL_Color color) => SDL_SetRenderDrawColor(renderer, color.r, color.g, color.b, color.a);
}
