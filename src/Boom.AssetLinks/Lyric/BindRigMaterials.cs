using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Assets.Lyric;

internal sealed class BindRigMaterials(string hero, Func<ReadOnlyMemory<byte>, int> view, Func<LyricDiffuseImage, ReadOnlyMemory<byte>>? png)
{
    private const string PART_NAME = "{0}/{1}/{2}";
    private const string BASE_TEXTURE = "baseColorTexture", METALLIC = "metallicFactor", ROUGHNESS = "roughnessFactor";
    private const string DDS = "MSFT_texture_dds", PNG_MIME = "image/png", DDS_MIME = "image/vnd-ms.dds";
    private const string MASK = "MASK", OPAQUE = "OPAQUE", BLEND = "BLEND";
    private const string VERSION = "version", LIT = "lit", CUTOUT = "cutout", SCALE = "scale", OFFSET = "offset", BEAM = "beam", GLASS = "glass", WATER = "water";
    private const int NONMETALLIC = 0, FULL_ROUGHNESS = 1, NO_EFFECT = 0, SURFACE_SCHEMA = 1;
    internal static JsonSerializerOptions JsonOptions { get; } = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    private readonly Dictionary<string, int> _textureIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _materialIds = new(StringComparer.Ordinal);
    public List<object> Materials { get; } = [];
    public List<object> Images { get; } = [];
    public List<object> Textures { get; } = [];
    public bool HasDds { get; private set; }

    public int Add(CryPart part) => Add(part, hero);

    public int Add(CryPart part, string owner)
    {
        var name = string.Format(System.Globalization.CultureInfo.InvariantCulture, PART_NAME, owner, part.Material, part.Slot);
        if (_materialIds.TryGetValue(name, out var material))
            return material;

        var surface = part.Surface ?? throw new InvalidDataException($"Missing resolved Wii U material {name}.");
        var pbr = new Dictionary<string, object> { [METALLIC] = NONMETALLIC, [ROUGHNESS] = FULL_ROUGHNESS };
        if (part.DiffuseImage is {} diffuse)
            pbr[BASE_TEXTURE] = new { index = _Texture(diffuse) };
        var alphaMode = surface.Glass.HasValue || surface.Water != null || surface.Beam > NO_EFFECT
            ? BLEND
            : surface.Cutout > NO_EFFECT
                ? MASK
                : OPAQUE;
        var fields = new Dictionary<string, object?> { [VERSION] = SURFACE_SCHEMA, [LIT] = surface.Lit, [CUTOUT] = surface.Cutout,
            [SCALE] = new[] { surface.Scale.X, surface.Scale.Y }, [OFFSET] = new[] { surface.Offset.X, surface.Offset.Y },
            [BEAM] = surface.Beam, [GLASS] = surface.Glass, [WATER] = surface.Water is {} water ? new { color = _Vector(water.Color), specular = _Vector(water.Specular),
                speed = water.Speed, tiling = water.Tiling, bump = water.Bump, power = water.Power, bias = water.Bias } : null };
        var extras = new { boomSurface = fields };
        material = Materials.Count;
        Materials.Add(new { name, pbrMetallicRoughness = pbr, alphaMode, doubleSided = true, alphaCutoff = alphaMode == MASK ? (float?)surface.Cutout : null, extras });
        _materialIds.Add(name, material);
        return material;
    }

    private int _Texture(LyricDiffuseImage image)
    {
        if (_textureIds.TryGetValue(image.Name, out var index))
            return index;

        index = Textures.Count;
        if (image.IsDds && png == null)
        {
            var only = Images.Count;
            Images.Add(new { name = image.Name, mimeType = DDS_MIME, bufferView = view(image.Bytes) });
            Textures.Add(new { extensions = new Dictionary<string, object> { [DDS] = new { source = only } } });
            HasDds = true;
            _textureIds.Add(image.Name, index);
            return index;
        }

        var source = Images.Count;
        Images.Add(new { name = image.Name, mimeType = PNG_MIME, bufferView = view(image.IsDds ? png!(image) : image.Bytes) });
        if (image.IsDds)
        {
            var compressed = Images.Count;
            Images.Add(new { name = image.Name, mimeType = DDS_MIME, bufferView = view(image.Bytes) });
            Textures.Add(new { source, extensions = new Dictionary<string, object> { [DDS] = new { source = compressed } } });
            HasDds = true;
        }
        else
            Textures.Add(new { source });
        _textureIds.Add(image.Name, index);
        return index;
    }

    private static float[] _Vector(Vector3 v) => [v.X, v.Y, v.Z];
}
