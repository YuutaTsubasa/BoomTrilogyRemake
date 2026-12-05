using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

[method: JsonConstructor]
public readonly record struct AtlasPoint(float X, float Y);

public readonly record struct AtlasMesh(AtlasPoint[] Positions, AtlasPoint[] TexCoords, int[] Indices)
{
    private const int TRIANGLE = 3, NO_REMAINDER = 0, FIRST_VERTEX = 0;

    internal bool IsValid() => _IsValid(Positions, TexCoords, Indices);

    private static bool _IsValid(AtlasPoint[] positions, AtlasPoint[] texCoords, int[] indices) => positions.Length >= TRIANGLE
        && positions.Length == texCoords.Length && indices.Length >= TRIANGLE && indices.Length % TRIANGLE == NO_REMAINDER
        && indices.All(i => i >= FIRST_VERTEX && i < positions.Length)
        && positions.Concat(texCoords).All(p => float.IsFinite(p.X) && float.IsFinite(p.Y));
}

public readonly record struct AtlasLayout(string Root, string Texture, IReadOnlyDictionary<string, AtlasMesh> Meshes)
{
    private const int EMPTY = 0;
    private const string TGA = ".tga";

    public static AtlasLayout Read(Stream source)
    {
        AtlasLayout? layout;
        try
        {
            layout = JsonSerializer.Deserialize(source, AtlasLayoutJson.Default.NullableAtlasLayout);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Invalid handheld atlas layout JSON.", ex);
        }

        if (layout is not {} value || !value._IsValid())
            throw new InvalidDataException("Invalid handheld atlas layout.");

        return value;
    }

    private bool _IsValid() => !string.IsNullOrWhiteSpace(Root) && RecipePath.IsFileName(Texture) && Texture.EndsWith(TGA, StringComparison.OrdinalIgnoreCase)
        && Meshes.Count != EMPTY && Meshes.All(p => !string.IsNullOrWhiteSpace(p.Key) && p.Value.IsValid());
}

[JsonSerializable(typeof(AtlasLayout?))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, GenerationMode = JsonSourceGenerationMode.Metadata,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectRequiredConstructorParameters = true,
    RespectNullableAnnotations = true, AllowDuplicateProperties = false)]
internal sealed partial class AtlasLayoutJson : JsonSerializerContext;
