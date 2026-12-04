using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal static unsafe class MenuPainter
{
    public const int WIDTH = 960, HEIGHT = 540;
    public const float HALF = .5f;
    private const float ORIGIN = 0f, MIN_LABEL_WIDTH = 130;
    private const float GAP = 3f, MARGIN = .94f, FULL_LOGO = .92f, PANEL_LOGO = .82f;
    private const float FULL_TOP = .18f, LYRIC_TOP = .20f, PANEL_TOP = .33f, FOOTER = 40, TEXT_SIZE = 20;
    private static readonly SDL_Color NAVY = new() { r = 17, g = 32, b = 51 }, GOLD = new() { r = 255, g = 206, b = 80 };

    public static void Draw(SDL_Renderer* renderer, TrilogyMenu menu, MenuArtwork?[] art, MenuFont font, float[] widths, MenuSaveSlots saves)
    {
        const byte DIM = 64, FOOTER_ALPHA = 234;
        const string CONTROLS = "Left / Right   Choose game      Enter   Select      Esc   Exit", TITLE = "Enter   Start      Esc   Back";
        const string FILES = "Left / Right   Choose file      Enter   Select      Esc   Back";
        const string HAS_SAVE = "Left / Right   Choose file      Enter   Continue      Y   Delete      Esc   Back";
        const string QUESTION = "Left / Right   Choose      Enter   Confirm      Esc   Cancel";
        const string MISSING = "Title not imported";
        if (!SDL_SetRenderDrawBlendMode(renderer, SDL_BlendMode.SDL_BLENDMODE_BLEND)
            || !SDL_SetRenderDrawColor(renderer, NAVY.r, NAVY.g, NAVY.b, byte.MaxValue) || !SDL_RenderClear(renderer))
            throw new IOException(SDL_GetError());

        var left = ORIGIN;
        Array.ForEach(MenuGame.ALL, game =>
        {
            var index = Array.IndexOf(MenuGame.ALL, game);
            var panel = new SDL_FRect { x = left, w = widths[index], h = HEIGHT };
            left += panel.w;
            if (panel.w < GAP)
                return;

            var full = menu.Page != MenuPage.Library && index == menu.Game;
            if (art[index] is {} layer)
            {
                _Background(renderer, layer.Background, panel);
                if (menu.Page != MenuPage.Slots || !full)
                    _Logo(renderer, layer.Logo, panel, full, game.HasCardAtlas);
            }
            else if (panel.w >= MIN_LABEL_WIDTH)
            {
                font.Draw(renderer, game.Name, panel.x + panel.w * HALF, HEIGHT * HALF, TEXT_SIZE);
                if (index == menu.Game)
                    font.Draw(renderer, MISSING, panel.x + panel.w * HALF, HEIGHT * HALF + TEXT_SIZE, TEXT_SIZE);
            }
            if (menu.Page != MenuPage.Library)
                return;

            if (index != menu.Game)
                _Box(renderer, panel, NAVY, DIM);
            else
                _Box(renderer, new() { x = panel.x, y = HEIGHT - FOOTER - GAP, w = panel.w, h = GAP }, GOLD, byte.MaxValue);
            _Box(renderer, new() { x = left - GAP, w = GAP, h = HEIGHT }, NAVY, byte.MaxValue);
        });
        if (menu.Page == MenuPage.Slots && art[menu.Game] is {} selected)
            _Slots(renderer, selected.Files, font, menu.Slot, saves.Occupied[menu.Game], saves.Progress[menu.Game], MenuGame.ALL[menu.Game].HasCardAtlas);
        _Box(renderer, new() { y = HEIGHT - FOOTER, w = WIDTH, h = FOOTER }, NAVY, FOOTER_ALPHA);
        var legend = menu.Page switch { MenuPage.Library => CONTROLS, MenuPage.Title => TITLE,
            _ when menu.Question != FileQuestion.None => QUESTION, _ when saves.Occupied[menu.Game][menu.Slot] => HAS_SAVE, _ => FILES };
        font.Draw(renderer, legend, WIDTH * HALF, HEIGHT - FOOTER + (FOOTER - TEXT_SIZE) * HALF, TEXT_SIZE);
    }

    private static void _Background(SDL_Renderer* renderer, PlayerTexture texture, SDL_FRect panel)
    {
        var width = Math.Min(texture.Width, texture.Height * panel.w / panel.h);
        var height = Math.Min(texture.Height, texture.Width * panel.h / panel.w);
        texture.Draw(renderer, panel, new() { x = (texture.Width - width) * HALF, y = (texture.Height - height) * HALF, w = width, h = height });
    }

    private static void _Logo(SDL_Renderer* renderer, PlayerTexture texture, SDL_FRect panel, bool full, bool lyric)
    {
        var width = Math.Min(panel.w * MARGIN, panel.h * (full ? FULL_LOGO : PANEL_LOGO));
        var top = full ? (lyric ? LYRIC_TOP : FULL_TOP) : PANEL_TOP;
        texture.Draw(renderer, new() { x = panel.x + (panel.w - width) * HALF, y = panel.h * top, w = width, h = width * texture.Height / texture.Width });
    }

    private static void _Slots(SDL_Renderer* renderer, PlayerTexture texture, MenuFont font, int active, bool[] saves, SaveCardProgress?[] progress, bool lyric)
    {
        const int CARD = 192, CARD_HEIGHT = 320, SPACE = 30, TOP = 85, FILE_Y = 386, TILE = 70;
        const int USED = 277, EMPTY = 12, ATLAS_W = 260, ATLAS_H = 460, FILE_SIZE = 25, DETAIL_SIZE = 17, OFFSET = 7, ONE = 1;
        const byte SHADE = 110, FOCUS = 245, DIM = 213;
        const string HEADING = "Select a file", CONTINUE = "Continue", NEW = "New game";
        const string FILE_PREFIX = "File ";
        if (lyric)
            _Box(renderer, new() { w = WIDTH, h = HEIGHT }, NAVY, SHADE);
        else
            texture.Draw(renderer, new() { w = WIDTH, h = HEIGHT });
        font.Draw(renderer, HEADING, WIDTH * HALF, SPACE, FILE_SIZE);
        Array.ForEach(Enumerable.Range(ONE, TrilogyMenu.FILES).ToArray(), number =>
        {
            var i = number - ONE;
            var x = WIDTH * HALF + (i - ONE) * (CARD + SPACE);
            var y = TOP + (active == i ? ORIGIN : SPACE * HALF);
            var label = lyric ? y + CARD_HEIGHT + OFFSET : FILE_Y + (i == active ? -OFFSET : ORIGIN);
            if (lyric)
                texture.Draw(renderer, new() { x = x - CARD * HALF, y = y, w = CARD, h = CARD_HEIGHT },
                    new() { x = saves[i] ? USED : EMPTY, w = ATLAS_W, h = ATLAS_H });
            else
            {
                _Box(renderer, new() { x = x - CARD * HALF, y = label, w = CARD, h = TILE }, NAVY, i == active ? FOCUS : DIM);
                if (i == active)
                    _Box(renderer, new() { x = x - CARD * HALF, y = label + TILE - GAP, w = CARD, h = GAP }, GOLD, byte.MaxValue);
            }
            font.Draw(renderer, FILE_PREFIX + number, x, label + GAP, FILE_SIZE, i == active);
            const string PERCENT = "%";
            var detail = progress[i]?.Percent is int percent ? percent + PERCENT : progress[i]?.Level;
            if (string.IsNullOrWhiteSpace(detail) || !saves[i])
                detail = saves[i] ? CONTINUE : NEW;
            font.Draw(renderer, font.Fit(detail, DETAIL_SIZE, CARD - OFFSET), x, label + SPACE + GAP, DETAIL_SIZE);
        });
    }

    private static void _Box(SDL_Renderer* renderer, SDL_FRect rect, SDL_Color color, byte alpha)
    {
        if (!SDL_SetRenderDrawColor(renderer, color.r, color.g, color.b, alpha) || !SDL_RenderFillRect(renderer, &rect))
            throw new IOException(SDL_GetError());
    }
}
