using System.Globalization;
using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display.Hud;
using Boom.Remake.Engine;
using SDL;

namespace Boom.Remake.Player;

internal static unsafe class PlanarHud
{
    private const float MARGIN = 26f, TEXT_SIZE = 26f, LINE_PITCH = 32f, HALF = .5f, SHADOW = 1f, LOGICAL_SCALE = 1f;
    private const int FIRST = 0;
    private const uint SHADOW_RGB = 0x0d1424;
    private static readonly Vector4 INK = Vector4.One, SHADE = new(.05f, .08f, .14f, .95f);
    private const string SHIELD = "Shield active", SEPARATOR = "  /  ", RINGS = "Rings {0}", COUNTS = "Rings {0}   Treasures {1}/{2}";

    internal static string[] Lines(CrystalAdventureRun run, int treasureTotal)
    {
        var counts = treasureTotal == FIRST ? string.Format(CultureInfo.InvariantCulture, RINGS, run.Rings)
            : string.Format(CultureInfo.InvariantCulture, COUNTS, run.Rings, run.TreasuresCollected, treasureTotal);
        var status = string.Join(SEPARATOR, new[] { run.ActorName, run.Shielded ? SHIELD : null }.OfType<string>());
        return string.IsNullOrEmpty(status) ? [counts] : [counts, status];
    }

    public static HudFont? ReadFont(LocalBundleReader bundle) =>
        bundle.TryRead(HudFont.METRICS_ID, out var metrics) && bundle.TryRead(HudFont.ATLAS_ID, out var atlas) ? HudFont.Read(metrics, atlas) : null;

    public static HudQuad[] Quads(HudFont font, CrystalAdventureRun run, int treasureTotal, int width, int height)
    {
        var scale = PlanarPreviewCamera.LogicalScale(width, height);
        var offset = (new Vector2(width, height) - new Vector2(PlanarPreviewCamera.WIDTH, PlanarPreviewCamera.HEIGHT) * scale) * HALF;
        var available = _Available(scale);
        return Lines(run, treasureTotal).SelectMany((line, index) =>
        {
            var origin = offset + new Vector2(MARGIN, _Top(index)) * scale;
            var size = TEXT_SIZE * scale;
            var measured = font.Measure(line, size);
            if (measured > available)
                size *= available / measured;

            var shadow = origin + Vector2.One * (SHADOW * scale);
            return font.Line(line, shadow, size, SHADE).Concat(font.Line(line, origin, size, INK));
        }).ToArray();
    }

    public static void Draw(MenuFont font, SDL_Renderer* renderer, CrystalAdventureRun run, int treasureTotal)
    {
        var lines = Lines(run, treasureTotal);
        Array.ForEach(Enumerable.Range(FIRST, lines.Length).ToArray(), index =>
        {
            var line = font.Fit(lines[index], TEXT_SIZE, _Available(LOGICAL_SCALE));
            font.DrawFrom(renderer, line, MARGIN + SHADOW, _Top(index) + SHADOW, TEXT_SIZE, SHADOW_RGB);
            font.DrawFrom(renderer, line, MARGIN, _Top(index), TEXT_SIZE);
        });
    }

    private static float _Available(float scale) => (PlanarPreviewCamera.WIDTH - MARGIN - MARGIN) * scale;

    private static float _Top(int index) => MARGIN + index * LINE_PITCH;
}
