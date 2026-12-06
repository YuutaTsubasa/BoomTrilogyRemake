using System.Globalization;
using System.Numerics;
using Boom.Remake.Display.Hud;

namespace Boom.Remake.Player.Lyric;

public static class LyricHud
{
    public const string LABEL = "RINGS";
    private const float MARGIN = .04f, SIZE = .06f, GAP = .3f, SHADOW = .045f;
    public static readonly Vector4 GOLD = new(1f, .81f, .31f, 1f), WHITE = Vector4.One, NAVY = new(.04f, .08f, .2f, .85f);

    public static HudFont? Font(Func<string, byte[]?> read) =>
        read(HudFont.METRICS_ID) is byte[] metrics && read(HudFont.ATLAS_ID) is byte[] atlas ? HudFont.Read(metrics, atlas) : null;

    public static HudQuad[] Quads(HudFont font, int rings, LyricTips? tips, string? tip, bool gamepad, uint width, uint height) =>
        tips?.Text(tip, gamepad) is string text ? [.. Quads(font, rings, width, height), .. LyricTips.Quads(font, text, width, height)] : Quads(font, rings, width, height);

    public static HudQuad[] Quads(HudFont font, int rings, uint width, uint height)
    {
        var size = height * SIZE;
        var corner = new Vector2(height * MARGIN, height * MARGIN);
        var count = rings.ToString(CultureInfo.InvariantCulture);
        var number = corner + Vector2.UnitX * (font.Measure(LABEL, size) + size * GAP);
        var shadow = Vector2.One * size * SHADOW;
        return font.Line(LABEL, corner + shadow, size, NAVY).Concat(font.Line(count, number + shadow, size, NAVY))
            .Concat(font.Line(LABEL, corner, size, GOLD)).Concat(font.Line(count, number, size, WHITE)).ToArray();
    }
}
