using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Assets;

public readonly record struct Liquid(Vector3 Color, Vector3 Specular, float Speed, float Tiling, float Bump, float Power, float Bias);

public readonly partial record struct LyricSurface(float Cutout, Vector2 Scale, Vector2 Offset, Liquid? Water, float Beam, float? Glass)
{
    public bool Lit { get; init; } = true;

    public Vector2[] Map(Vector2[] uv)
    {
        var (scale, offset) = (Scale, Offset);
        return scale == Vector2.One && offset == Vector2.Zero ? uv : Array.ConvertAll(uv, v => v * scale + offset);
    }

    private const string EXTRAS = "extras", SURFACE = "boomSurface", VERSION = "version", LIT = "lit", CUTOUT_VALUE = "cutout";
    private const string SCALE = "scale", OFFSET = "offset", BEAM = "beam", GLASS = "glass", WATER = "water";
    private const string COLOR = "color", SPECULAR = "specular", SPEED = "speed", TILING = "tiling", BUMP = "bump", POWER_VALUE = "power", BIAS_VALUE = "bias";
    private const int SCHEMA = 1;

    internal static LyricSurface? FromMaterial(JsonElement material)
    {
        if (!material.TryGetProperty(EXTRAS, out var extras) || extras.ValueKind != JsonValueKind.Object || !extras.TryGetProperty(SURFACE, out var surface))
            return null;

        if (surface.GetProperty(VERSION).GetInt32() != SCHEMA)
            throw new InvalidDataException("Unknown Wii U surface version.");

        var glass = surface.GetProperty(GLASS);
        return new(_Number(surface, CUTOUT_VALUE), GlbData.Packed<Vector2>(surface.GetProperty(SCALE)),
            GlbData.Packed<Vector2>(surface.GetProperty(OFFSET)), _Water(surface.GetProperty(WATER)),
            _Number(surface, BEAM), glass.ValueKind == JsonValueKind.Null ? null : _Number(surface, GLASS))
            { Lit = surface.GetProperty(LIT).GetBoolean() };
    }

    private static Liquid? _Water(JsonElement water) => water.ValueKind == JsonValueKind.Null ? null
        : new(GlbData.Packed<Vector3>(water.GetProperty(COLOR)), GlbData.Packed<Vector3>(water.GetProperty(SPECULAR)),
            _Number(water, SPEED), _Number(water, TILING), _Number(water, BUMP), _Number(water, POWER_VALUE), _Number(water, BIAS_VALUE));

    private static float _Number(JsonElement fields, string name)
    {
        var value = fields.GetProperty(name).GetSingle();
        return float.IsFinite(value) ? value : throw new InvalidDataException("Nonfinite Wii U surface field: " + name);
    }
}
