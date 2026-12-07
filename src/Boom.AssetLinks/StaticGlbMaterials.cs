using System.Numerics;
using Boom.Remake.Images;

namespace Boom.Remake.Assets;

internal sealed class StaticGlbMaterials(GlbBuffers buffers, IReadOnlyDictionary<uint, HandheldMaterialHeader> headers,
    IReadOnlyDictionary<uint, RgbaImage> diffuseTextures)
{
    internal readonly record struct Material(Pbr PbrMetallicRoughness, string AlphaMode, bool DoubleSided,
        Dictionary<string, UnlitExtension>? Extensions, SourceFlags Extras);
    internal readonly record struct Pbr(float[] BaseColorFactor, float MetallicFactor, float RoughnessFactor, TextureBinding? BaseColorTexture);
    internal readonly record struct TextureBinding(int Index);
    internal readonly record struct SourceFlags(uint SourceMaterialId, byte BlendMode, byte CullMode);
    internal readonly record struct UnlitExtension;
    internal readonly record struct Image(int BufferView, string MimeType);
    internal readonly record struct Texture(int Source);

    private const uint NO_TEXTURE = 0;
    private const int EMPTY = 0, RGBA = 4;
    private const float NONMETALLIC = 0f, FULL_ROUGHNESS = 1f;
    private const string OPAQUE = "OPAQUE", BLEND = "BLEND", MASK = "MASK", UNLIT = "KHR_materials_unlit", PNG = "image/png";
    private readonly Dictionary<uint, int> _materials = [], _textures = [];
    public List<Material> Materials { get; } = [];
    public List<Image> Images { get; } = [];
    public List<Texture> Textures { get; } = [];
    public string[]? ExtensionsUsed => Materials.Any(material => material.Extensions != null) ? [UNLIT] : null;

    public HandheldMaterialHeader Header(uint id) => headers.TryGetValue(id, out var header) && header.Id == id
        ? header : throw new InvalidDataException($"Missing static scene material {id}.");

    public int Add(HandheldMaterialHeader header)
    {
        if (_materials.TryGetValue(header.Id, out var known))
            return known;

        var pbr = new Pbr(_Color(header.Tint), NONMETALLIC, FULL_ROUGHNESS, _Texture(header.DiffuseId));
        var mode = header.AlphaBlend
            ? BLEND
            : header.UsesOpaquePass
                ? OPAQUE
                : MASK;
        var extensions = header.Lit ? null : new Dictionary<string, UnlitExtension> { [UNLIT] = new() };
        var index = Materials.Count;
        Materials.Add(new(pbr, mode, DoubleSided: true, extensions, new(header.Id, header.BlendMode, header.CullMode)));
        _materials.Add(header.Id, index);
        return index;
    }

    private TextureBinding? _Texture(uint id)
    {
        if (id == NO_TEXTURE)
            return null;

        if (_textures.TryGetValue(id, out var known))
            return new(known);

        if (!diffuseTextures.TryGetValue(id, out var image))
            throw new InvalidDataException($"Missing static scene diffuse texture {id}.");

        if (image?.Rgba is not { } rgba || image.Width <= EMPTY || image.Height <= EMPTY || rgba.Length % RGBA != EMPTY
            || (long)image.Width * image.Height != rgba.Length / RGBA)
            throw new InvalidDataException($"Invalid RGBA dimensions for static scene diffuse texture {id}.");

        var png = PngImage.Encode(image);
        var index = Textures.Count;
        Textures.Add(new(Images.Count));
        Images.Add(new(buffers.View(png, null), PNG));
        _textures.Add(id, index);
        return new(index);
    }

    private static float[] _Color(Vector4 color) => [color.X, color.Y, color.Z, color.W];
}
