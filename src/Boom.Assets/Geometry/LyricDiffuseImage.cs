using System.Text.Json;

namespace Boom.Remake.Assets;

public sealed class LyricDiffuseImage(string name, bool isDds, ReadOnlyMemory<byte> bytes)
{
    public string Name { get; } = name;
    public bool IsDds { get; } = isDds;
    public ReadOnlyMemory<byte> Bytes { get; } = bytes;
}

internal sealed class LyricDiffuseImages(GlbData data)
{
    private const string PBR = "pbrMetallicRoughness", BASE = "baseColorTexture", INDEX = "index", TEXTURES = "textures";
    private const string IMAGES = "images", SOURCE = "source", NAME = "name", VIEW = "bufferView", MIME = "mimeType";
    private const string EXTENSIONS = "extensions", DDS = "MSFT_texture_dds", PNG_TYPE = "image/png", DDS_TYPE = "image/vnd-ms.dds";
    private readonly Dictionary<int, LyricDiffuseImage> _textures = [];

    public LyricDiffuseImage? ForMaterial(JsonElement material)
    {
        if (!material.TryGetProperty(PBR, out var pbr) || !pbr.TryGetProperty(BASE, out var diffuse))
            return null;

        var id = diffuse.GetProperty(INDEX).GetInt32();
        if (_textures.TryGetValue(id, out var existing))
            return existing;

        var texture = data.Root.GetProperty(TEXTURES)[id];
        var images = data.Root.GetProperty(IMAGES);
        var compressed = texture.TryGetProperty(EXTENSIONS, out var extensions) && extensions.TryGetProperty(DDS, out _);
        var binding = compressed ? extensions.GetProperty(DDS) : texture;
        var image = images[binding.GetProperty(SOURCE).GetInt32()];
        var named = texture.TryGetProperty(SOURCE, out var fallback) ? images[fallback.GetInt32()] : image;
        var name = named.GetProperty(NAME).GetString() ?? throw new InvalidDataException("Unnamed level texture.");
        if (image.GetProperty(MIME).GetString() != (compressed ? DDS_TYPE : PNG_TYPE))
            throw new InvalidDataException("Unexpected embedded image type in " + name);

        var result = new LyricDiffuseImage(name, compressed, data.View(image.GetProperty(VIEW).GetInt32()).ToArray());
        _textures.Add(id, result);
        return result;
    }
}
