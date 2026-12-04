using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Boom.Remake.Assets.Lyric;

internal static class CryMaterialSurface
{
    private const float ZERO = 0f, ONE = 1f, CUTOUT = .3f, FLOW = .25f, DEFAULT_BUMP = .25f, POWER = 4f, BIAS = .1f, GLOW = .09f;
    private const string MASK = "StringGenMask", ILLUM = "brb_illum", OPACITY = "Opacity", DECAL = "DECAL", ALPHA_GLOW = "DECAL_ALPHAGLOW";
    private const string GLOSS = "GLOSS_DIFFUSEALPHA", ALPHA_TEST = "AlphaTest", LIQUID = "brb_liquid", BEAM = "brb_beam", GLASS = "brb_glass";
    private const string MOD = "TexMod", TILE_U = "TileU", TILE_V = "TileV", OFFSET_U = "OffsetU", OFFSET_V = "OffsetV", PARAMETERS = "PublicParams";
    private const string COLOR = "LiquidColor", SPECULAR = "Specular", SPEED = "FlowSpeed", TILING = "FlowTilling", BUMP = "BumpScale";
    private const string FRESNEL_POWER = "FresnelPower", FRESNEL_BIAS = "FresnelBias", GLOW_AMOUNT = "GlowAmount";
    private const string HDR_SKY = "skyhdr", SKY = "sky", PARTICLES = "particles", BRB_PARTICLES = "brb_particles", WATER = "water", WATERFALL = "brb_waterfall";
    private const char FLAG = '%', COMMA = ',';
    private static readonly HashSet<string> UNLIT = [HDR_SKY, SKY, BEAM, PARTICLES, BRB_PARTICLES, WATER, LIQUID, WATERFALL];

    public static LyricSurface Read(XElement material, XElement? diffuse, string? shader)
    {
        var mask = (string?)material.Attribute(MASK) ?? string.Empty;
        var solid = shader == ILLUM && ((float?)material.Attribute(OPACITY) ?? ONE) >= ONE && !mask.Split(FLAG).Any(flag =>
            flag.StartsWith(DECAL, StringComparison.OrdinalIgnoreCase) && !flag.Equals(ALPHA_GLOW, StringComparison.OrdinalIgnoreCase));
        var cutout = (float?)material.Attribute(ALPHA_TEST) ?? (solid || shader == LIQUID || mask.Contains(GLOSS, StringComparison.OrdinalIgnoreCase) ? ZERO : CUTOUT);
        var uv = diffuse?.Element(MOD);
        var scale = new Vector2((float?)uv?.Attribute(TILE_U) ?? ONE, (float?)uv?.Attribute(TILE_V) ?? ONE);
        var offset = new Vector2((float?)uv?.Attribute(OFFSET_U) ?? ZERO, (float?)uv?.Attribute(OFFSET_V) ?? ZERO);
        var p = material.Element(PARAMETERS);
        Liquid? water = shader == LIQUID && p?.Attribute(COLOR) is {} tint
            ? new Liquid(_Vector(tint.Value, Vector3.Zero), _Vector((string?)material.Attribute(SPECULAR), Vector3.One),
                (float?)p.Attribute(SPEED) ?? FLOW, (float?)p.Attribute(TILING) ?? ONE, (float?)p.Attribute(BUMP) ?? DEFAULT_BUMP,
                (float?)p.Attribute(FRESNEL_POWER) ?? POWER, (float?)p.Attribute(FRESNEL_BIAS) ?? BIAS) : null;
        var beam = shader == BEAM ? GLOW * ((float?)material.Attribute(GLOW_AMOUNT) ?? ONE) : ZERO;
        float? glass = shader == GLASS ? Math.Clamp((float?)p?.Attribute(FRESNEL_BIAS) ?? BIAS, BIAS, ONE) : null;
        return new(cutout, scale, offset, water, beam, glass) { Lit = shader == null || !UNLIT.Contains(shader) };
    }

    private static Vector3 _Vector(string? text, Vector3 fallback) => text?.Split(COMMA) is [var x, var y, var z]
        && float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var a) && float.TryParse(y, NumberStyles.Float, CultureInfo.InvariantCulture, out var b)
        && float.TryParse(z, NumberStyles.Float, CultureInfo.InvariantCulture, out var c) ? new(a, b, c) : fallback;
}
