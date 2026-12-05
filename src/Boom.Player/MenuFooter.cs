using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal static unsafe class MenuFooter
{
    private const float GAP = 8, GROUP = 18, PAD = 7, KEY_HEIGHT = 21, EDGE = 2, SIZE = 17, KEY_SIZE = 15;
    private const float ONE = 1, KEY_BASELINE = 4, LABEL_BASELINE = 3;
    private static readonly SDL_Color KEY_FACE = new() { r = 0x35, g = 0x4b, b = 0x60 }, KEY_EDGE = new() { r = 0x72, g = 0x93, b = 0xaa };

    public static void Draw(SDL_Renderer* renderer, MenuFont font, MenuHint[] hints, float width, float top, float height)
    {
        var total = hints.Sum(hint => _Width(font, hint)) - GROUP;
        var scale = Math.Min(ONE, width / Math.Max(ONE, total));
        var x = (width - total * scale) * MenuPainter.HALF;
        var y = top + (height - KEY_HEIGHT * scale) * MenuPainter.HALF;
        Array.ForEach(hints, hint => x = _Hint(renderer, font, hint, x, y, scale));
    }

    private static float _Width(MenuFont font, MenuHint hint) =>
        font.Width(hint.Key, KEY_SIZE) + PAD + PAD + GAP + font.Width(hint.Action, SIZE) + GROUP;

    private static float _Hint(SDL_Renderer* renderer, MenuFont font, MenuHint hint, float x, float y, float scale)
    {
        var key = (font.Width(hint.Key, KEY_SIZE) + PAD + PAD) * scale;
        _Fill(renderer, new() { x = x, y = y, w = key, h = KEY_HEIGHT * scale }, KEY_EDGE);
        _Fill(renderer, new() { x = x, y = y, w = key, h = (KEY_HEIGHT - EDGE) * scale }, KEY_FACE);
        font.DrawFrom(renderer, hint.Key, x + PAD * scale, y + KEY_BASELINE * scale, KEY_SIZE * scale);
        x += key + GAP * scale;
        font.DrawFrom(renderer, hint.Action, x, y + LABEL_BASELINE * scale, SIZE * scale);
        return x + (font.Width(hint.Action, SIZE) + GROUP) * scale;
    }

    private static void _Fill(SDL_Renderer* renderer, SDL_FRect rect, SDL_Color color)
    {
        if (!SDL_SetRenderDrawColor(renderer, color.r, color.g, color.b, byte.MaxValue) || !SDL_RenderFillRect(renderer, &rect))
            throw new IOException(SDL_GetError());
    }
}
