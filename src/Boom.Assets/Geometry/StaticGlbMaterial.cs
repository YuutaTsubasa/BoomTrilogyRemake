using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Assets;

public enum StaticGlbAlphaMode { Opaque, Mask, Blend }

public readonly record struct StaticGlbMaterial(Vector4 Tint, ReadOnlyMemory<byte>? DiffusePng, StaticGlbAlphaMode AlphaMode, float AlphaCutoff,
    bool Unlit, bool DoubleSided, uint? SourceMaterialId, byte? SourceBlendMode, byte? SourceCullMode)
{
    private const string MATERIALS = "materials", PBR = "pbrMetallicRoughness", BASE_COLOR = "baseColorFactor", BASE_TEXTURE = "baseColorTexture";
    private const string ALPHA_MODE = "alphaMode", ALPHA_CUTOFF = "alphaCutoff", DOUBLE_SIDED = "doubleSided";
    private const string EXTENSIONS = "extensions", UNLIT = "KHR_materials_unlit", EXTRAS = "extras";
    private const string SOURCE_MATERIAL = "sourceMaterialId", BLEND_MODE = "blendMode", CULL_MODE = "cullMode";
    private const string INDEX = "index", TEX_COORD = "texCoord", TEXTURES = "textures", IMAGES = "images", SOURCE = "source";
    private const string MIME_TYPE = "mimeType", PNG = "image/png", BUFFER_VIEW = "bufferView", URI = "uri";
    private const string OPAQUE = "OPAQUE", MASK = "MASK", BLEND = "BLEND";
    private const int PRIMARY_UV = 0;
    private const float DEFAULT_CUTOFF = .5f, MIN = 0f, MAX = 1f;
    private static readonly byte[] PNG_SIGNATURE = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];

    internal static StaticGlbMaterial[] Read(GlbData data) => data.Root.TryGetProperty(MATERIALS, out var materials)
        ? materials.Items().Select(material => _Material(data, material)).ToArray() : [];

    private static StaticGlbMaterial _Material(GlbData data, JsonElement material)
    {
        var tint = Vector4.One;
        ReadOnlyMemory<byte>? png = null;
        if (material.TryGetProperty(PBR, out var pbr))
        {
            if (pbr.TryGetProperty(BASE_COLOR, out var factor))
                tint = GlbData.Packed<Vector4>(factor);

            if (pbr.TryGetProperty(BASE_TEXTURE, out var texture))
                png = _Png(data, texture);
        }

        var cutoff = material.TryGetProperty(ALPHA_CUTOFF, out var alphaCutoff) ? alphaCutoff.GetSingle() : DEFAULT_CUTOFF;
        if (!_Unit(tint.X) || !_Unit(tint.Y) || !_Unit(tint.Z) || !_Unit(tint.W))
            throw new InvalidDataException("Invalid static GLB tint.");

        if (!float.IsFinite(cutoff) || cutoff < MIN)
            throw new InvalidDataException("Invalid static GLB tint or alpha cutoff.");

        var unlit = _Unlit(material);
        var doubleSided = material.TryGetProperty(DOUBLE_SIDED, out var sided) && sided.GetBoolean();
        var extras = material.TryGetProperty(EXTRAS, out var flags) && flags.ValueKind == JsonValueKind.Object ? flags : default;
        return new(tint, png, _Alpha(material), cutoff, unlit, doubleSided, _SourceId(extras), _SourceByte(extras, BLEND_MODE), _SourceByte(extras, CULL_MODE));
    }

    private static bool _Unlit(JsonElement material)
    {
        if (!material.TryGetProperty(EXTENSIONS, out var extensions) || !extensions.TryGetProperty(UNLIT, out var unlit))
            return false;

        if (unlit.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Invalid static GLB unlit extension.");

        return true;
    }

    private static StaticGlbAlphaMode _Alpha(JsonElement material) =>
        (material.TryGetProperty(ALPHA_MODE, out var value) ? value.GetString() : OPAQUE) switch
        {
            OPAQUE => StaticGlbAlphaMode.Opaque,
            MASK => StaticGlbAlphaMode.Mask,
            BLEND => StaticGlbAlphaMode.Blend,
            _ => throw new InvalidDataException("Unknown static GLB alpha mode.")
        };

    private static ReadOnlyMemory<byte> _Png(GlbData data, JsonElement binding)
    {
        if (binding.TryGetProperty(TEX_COORD, out var coord) && coord.GetInt32() != PRIMARY_UV)
            throw new InvalidDataException("Static GLB diffuse textures require TEXCOORD_0.");

        var index = binding.GetProperty(INDEX).GetInt32();
        var texture = data.Root.GetProperty(TEXTURES)[index];
        var image = data.Root.GetProperty(IMAGES)[texture.GetProperty(SOURCE).GetInt32()];
        if (image.TryGetProperty(URI, out _) || image.GetProperty(MIME_TYPE).GetString() != PNG)
            throw new InvalidDataException("Static GLB diffuse images must be embedded PNGs.");

        var png = data.View(image.GetProperty(BUFFER_VIEW).GetInt32());
        if (!png.Span.StartsWith(PNG_SIGNATURE))
            throw new InvalidDataException("Invalid embedded static GLB PNG header.");

        return png;
    }

    private static uint? _SourceId(JsonElement extras) =>
        extras.ValueKind == JsonValueKind.Object && extras.TryGetProperty(SOURCE_MATERIAL, out var value) ? value.GetUInt32() : null;

    private static byte? _SourceByte(JsonElement extras, string key) =>
        extras.ValueKind == JsonValueKind.Object && extras.TryGetProperty(key, out var value) ? value.GetByte() : null;

    private static bool _Unit(float value) => value is >= MIN and <= MAX;
}
