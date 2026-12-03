using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

[method: JsonConstructor]
public readonly record struct AtlasPoint(float X, float Y);

public sealed record AtlasMesh(AtlasPoint[] Positions, AtlasPoint[] TexCoords, int[] Indices)
{
    private const int TRIANGLE = 3, ZERO = 0;

    internal bool IsValid() => Positions.Length >= TRIANGLE && Positions.Length == TexCoords.Length
        && Indices.Length >= TRIANGLE && Indices.Length % TRIANGLE == ZERO
        && Indices.All(i => i >= ZERO && i < Positions.Length)
        && Positions.Concat(TexCoords).All(p => float.IsFinite(p.X) && float.IsFinite(p.Y));
}

public sealed record AtlasLayout(string Root, string Texture, IReadOnlyDictionary<string, AtlasMesh> Meshes)
{
    private const int EMPTY = 0;
    private const string TGA = ".tga";

    public static AtlasLayout Read(Stream source)
    {
        var layout = JsonSerializer.Deserialize<AtlasLayout>(source, AssetLink.JSON);
        if (layout == null || string.IsNullOrWhiteSpace(layout.Root) || !RecipePath.IsFileName(layout.Texture) || !layout.Texture.EndsWith(TGA, StringComparison.OrdinalIgnoreCase)
            || layout.Meshes.Count == EMPTY || !layout.Meshes.All(p => !string.IsNullOrWhiteSpace(p.Key) && p.Value is {} mesh && mesh.IsValid()))
            throw new InvalidDataException("Invalid handheld atlas layout.");

        return layout;
    }
}
