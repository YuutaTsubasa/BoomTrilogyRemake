using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

[method: JsonConstructor]
public readonly record struct AtlasPoint(float X, float Y);

public sealed record AtlasMesh(AtlasPoint[] Positions, AtlasPoint[] TexCoords, int[] Indices)
{
    private const int TRIANGLE = 3, NO_REMAINDER = 0, FIRST_VERTEX = 0;

    internal bool IsValid() => Positions.Length >= TRIANGLE && Positions.Length == TexCoords.Length
        && Indices.Length >= TRIANGLE && Indices.Length % TRIANGLE == NO_REMAINDER
        && Indices.All(i => i >= FIRST_VERTEX && i < Positions.Length)
        && Positions.Concat(TexCoords).All(p => float.IsFinite(p.X) && float.IsFinite(p.Y));
}

public sealed record AtlasLayout(string Root, string Texture, IReadOnlyDictionary<string, AtlasMesh> Meshes)
{
    private const int EMPTY = 0;
    private const string TGA = ".tga";

    public static AtlasLayout Read(Stream source)
    {
        AtlasLayout? layout;
        try
        {
            layout = JsonSerializer.Deserialize(source, AtlasLayoutJson.Default.AtlasLayout);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Invalid handheld atlas layout JSON.", ex);
        }
        if (layout == null || string.IsNullOrWhiteSpace(layout.Root) || !RecipePath.IsFileName(layout.Texture) || !layout.Texture.EndsWith(TGA, StringComparison.OrdinalIgnoreCase)
            || layout.Meshes.Count == EMPTY || !layout.Meshes.All(p => !string.IsNullOrWhiteSpace(p.Key) && p.Value is {} mesh && mesh.IsValid()))
            throw new InvalidDataException("Invalid handheld atlas layout.");

        return layout;
    }
}

[JsonSerializable(typeof(AtlasLayout))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, GenerationMode = JsonSourceGenerationMode.Metadata,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectRequiredConstructorParameters = true,
    RespectNullableAnnotations = true, AllowDuplicateProperties = false)]
internal sealed partial class AtlasLayoutJson : JsonSerializerContext;
