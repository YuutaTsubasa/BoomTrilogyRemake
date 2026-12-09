using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal static unsafe class MenuPainter
{
    public const int WIDTH = 960, HEIGHT = 540;
    public const float HALF = .5f;
    private const float ORIGIN = 0f, MIN_LABEL_WIDTH = 130, SPACE = 30, FILE_SIZE = 25;
    private const int FIRST_FILE = 0, CARD = 192, INSET = 20, NUDGE = 6, DETAIL_SIZE = 17;
    private const string FILE_PREFIX = "File ";
    private const float GAP = 3f, MARGIN = .94f, FULL_LOGO = .92f, PANEL_LOGO = .82f;
    private const float FULL_TOP = .18f, LYRIC_TOP = .20f, PANEL_TOP = .33f, LYRIC_PANEL_TOP = .36f, FOOTER = 48, TEXT_SIZE = 20;
    private static readonly SDL_Color NAVY = new() { r = 17, g = 32, b = 51 }, GOLD = new() { r = 255, g = 206, b = 80 };

    public static void Draw(SDL_Renderer* renderer, TrilogyMenu menu, MenuArtwork?[] art, MenuFont font, float[] widths, MenuSaveSlots saves, MenuControls controls)
    {
        const byte FOOTER_ALPHA = 245;
        if (!SDL_SetRenderDrawBlendMode(renderer, SDL_BlendMode.SDL_BLENDMODE_BLEND)
            || !SDL_SetRenderDrawColor(renderer, NAVY.r, NAVY.g, NAVY.b, byte.MaxValue) || !SDL_RenderClear(renderer))
            throw new IOException(SDL_GetError());

        var left = ORIGIN;
        Array.ForEach(MenuGame.ALL, game =>
        {
            var index = Array.IndexOf(MenuGame.ALL, game);
            var panel = new SDL_FRect { x = left, w = widths[index], h = HEIGHT };
            left += panel.w;
            if (panel.w >= GAP)
                _Panel(renderer, menu, art[index], font, panel, index);
        });
        if (menu.Page == MenuPage.Slots)
            _Slots(renderer, art[menu.Game]?.Files.Texture, font, menu.Slot, saves.Occupied[menu.Game], saves.Progress[menu.Game], MenuGame.ALL[menu.Game].HasCardAtlas);

        _Box(renderer, new() { y = HEIGHT - FOOTER, w = WIDTH, h = FOOTER }, NAVY, FOOTER_ALPHA);
        MenuFooter.Draw(renderer, font, controls.Legend(menu, saves.Occupied[menu.Game][menu.Slot]), WIDTH, HEIGHT - FOOTER, FOOTER);
    }

    private static void _Panel(SDL_Renderer* renderer, TrilogyMenu menu, MenuArtwork? art, MenuFont font, SDL_FRect panel, int index)
    {
        const byte DIM = 64;
        const string MISSING = "Title not imported";
        var game = MenuGame.ALL[index];
        var full = menu.Page != MenuPage.Library && index == menu.Game;
        if (art is {} layer)
        {
            _Background(renderer, layer.Background.Texture, panel);
            if (menu.Page != MenuPage.Slots || !full)
                _Logo(renderer, layer.Logo, panel, full, game);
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
        _Box(renderer, new() { x = panel.x + panel.w - GAP, w = GAP, h = HEIGHT }, NAVY, byte.MaxValue);
    }

    private static void _Background(SDL_Renderer* renderer, PlayerTexture texture, SDL_FRect panel)
    {
        var width = Math.Min(texture.Width, texture.Height * panel.w / panel.h);
        var height = Math.Min(texture.Height, texture.Width * panel.h / panel.w);
        texture.Draw(renderer, panel, new() { x = (texture.Width - width) * HALF, y = (texture.Height - height) * HALF, w = width, h = height });
    }

    private static void _Logo(SDL_Renderer* renderer, PlayerTexture texture, SDL_FRect panel, bool full, MenuGame game)
    {
        var width = Math.Min(panel.w * MARGIN, panel.h * (full ? FULL_LOGO : PANEL_LOGO));
        var top = _LogoTop(game, full);
        var frame = full && game.Id == MenuGame.CRYSTAL ? CrystalTitleFrame.Logo(panel, FOOTER, (float)texture.Width / texture.Height)
            : new SDL_FRect { x = panel.x + (panel.w - width) * HALF, y = panel.h * top, w = width, h = width * texture.Height / texture.Width };
        texture.Draw(renderer, frame);
    }

    private static float _LogoTop(MenuGame game, bool full) => (game.HasCardAtlas, full) switch
    {
        (true, true) => LYRIC_TOP,
        (true, false) => LYRIC_PANEL_TOP,
        (false, true) => FULL_TOP,
        _ => PANEL_TOP
    };

    private static void _Slots(SDL_Renderer* renderer, PlayerTexture? texture, MenuFont font, int active, bool[] saves, SaveCardProgress?[] progress, bool lyric)
    {
        const byte SHADE = 110;
        if (lyric || texture == null)
            _Box(renderer, new() { w = WIDTH, h = HEIGHT }, NAVY, SHADE);
        else
            texture.Draw(renderer, new() { w = WIDTH, h = HEIGHT });
        _Heading(renderer, font);
        var cards = lyric ? texture : null;
        Array.ForEach(Enumerable.Range(FIRST_FILE, TrilogyMenu.FILES).ToArray(), i =>
            _Card(renderer, cards, font, i, i == active, saves[i], progress[i]));
    }

    private static void _Card(SDL_Renderer* renderer, PlayerTexture? cards, MenuFont font, int i, bool focused, bool saved, SaveCardProgress? progress)
    {
        const int CARD_HEIGHT = 320, TOP = 85, FILE_Y = 386;
        const int USED = 277, EMPTY = 12, ATLAS_W = 260, ATLAS_H = 460, OFFSET = 7, CAPTION = 28, ONE = 1;
        var x = WIDTH * HALF + (i - ONE) * (CARD + SPACE);
        var name = FILE_PREFIX + (i + ONE);
        if (cards == null)
        {
            _Tile(renderer, font, name, _Detail(saved, progress), x - CARD * HALF, FILE_Y + (focused ? -NUDGE : ORIGIN), focused);
            return;
        }

        var y = TOP + (focused ? ORIGIN : SPACE * HALF);
        var label = y + CARD_HEIGHT + OFFSET;
        cards.Draw(renderer, new() { x = x - CARD * HALF, y = y, w = CARD, h = CARD_HEIGHT },
            new() { x = saved ? USED : EMPTY, w = ATLAS_W, h = ATLAS_H });
        font.Draw(renderer, name, x, label, FILE_SIZE, focused);
        font.Draw(renderer, font.Fit(_Detail(saved, progress), DETAIL_SIZE, CARD - INSET), x, label + CAPTION, DETAIL_SIZE);
    }

    private static void _Tile(SDL_Renderer* renderer, MenuFont font, string name, string detail, float x, float y, bool focused)
    {
        const int TILE = 79, DETAIL_TOP = 37;
        const byte FOCUS = 247, DIM = 215;
        _Box(renderer, new() { x = x, y = y, w = CARD, h = TILE }, NAVY, focused ? FOCUS : DIM);
        font.DrawFrom(renderer, name, x + INSET, y + INSET * HALF, FILE_SIZE);
        font.DrawFrom(renderer, font.Fit(detail, DETAIL_SIZE, CARD - INSET), x + INSET, y + DETAIL_TOP, DETAIL_SIZE, MenuFont.MUTED);
        if (!focused)
            return;

        _Box(renderer, new() { x = x, y = y + TILE - GAP, w = CARD, h = GAP }, GOLD, byte.MaxValue);
    }

    private static void _Heading(SDL_Renderer* renderer, MenuFont font)
    {
        const int LEFT = 32, TOP = 24, WIDE = 182, TALL = 48, SIZE = 30;
        const byte SOLID = 247;
        const string HEADING = "Select a file";
        var wide = Math.Max(WIDE, font.Width(HEADING, SIZE) + INSET + INSET);
        _Box(renderer, new() { x = LEFT, y = TOP, w = wide, h = TALL }, NAVY, SOLID);
        _Box(renderer, new() { x = LEFT, y = TOP, w = GAP, h = TALL }, GOLD, byte.MaxValue);
        font.DrawFrom(renderer, HEADING, LEFT + INSET, TOP + INSET * HALF, SIZE);
    }

    private static string _Detail(bool saved, SaveCardProgress? progress)
    {
        const string CONTINUE = "Continue", NEW = "New game";
        if (!saved)
            return NEW;

        var detail = progress?.Label;
        return string.IsNullOrWhiteSpace(detail) ? CONTINUE : detail;
    }

    private static void _Box(SDL_Renderer* renderer, SDL_FRect rect, SDL_Color color, byte alpha)
    {
        if (!SDL_SetRenderDrawColor(renderer, color.r, color.g, color.b, alpha) || !SDL_RenderFillRect(renderer, &rect))
            throw new IOException(SDL_GetError());
    }
}
