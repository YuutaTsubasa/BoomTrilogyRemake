using SDL;

namespace Boom.Remake.Player;

internal static class CrystalTitleFrame
{
    private const float TOP_WIDTH = 400, TOP_HEIGHT = 240, LAYER_WIDTH = 512, LAYER_TOP = -34, HALF = .5f;

    public static SDL_FRect Logo(SDL_FRect panel, float footer, float aspect)
    {
        var scale = Math.Min(panel.w / TOP_WIDTH, (panel.h - footer) / TOP_HEIGHT);
        var width = LAYER_WIDTH * scale;
        return new() { x = panel.x + (panel.w - width) * HALF, y = panel.y + LAYER_TOP * scale, w = width, h = width / aspect };
    }
}
