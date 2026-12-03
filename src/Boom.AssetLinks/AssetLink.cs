using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

[method: JsonConstructor]
internal readonly record struct AssetLink(int Version, string Id, Game Game, AssetKind Kind, string Source, AssetFormat Format, ImportOptions Parameters)
{
    private const int SCHEMA = 1, MAX_ID_LENGTH = 100;
    private const char SEGMENT = '.', HYPHEN = '-';

    public static readonly JsonSerializerOptions JSON = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
        Converters = { new RecipeEnum<Game>(), new RecipeEnum<AssetKind>(), new RecipeEnum<AssetFormat>(), new RecipeEnum<ImageFilter>(), new RecipeEnum<CatalogMode>() }
    };

    public void Validate()
    {
        if (Version != SCHEMA)
            throw new InvalidDataException($"version must be {SCHEMA}.");

        ValidateId(Id);
        var prefix = RecipeEnum<Game>.Name(Game) + SEGMENT;
        if (!Id.StartsWith(prefix, StringComparison.Ordinal))
            throw new InvalidDataException($"id must start with {prefix}");

        if (!RecipePath.IsDiscPath(Source))
            throw new InvalidDataException("source must be an absolute disc path with no empty or relative segments.");

        ConversionRules.Validate(this);
    }

    public static void ValidateId(string id)
    {
        if (id.Length > MAX_ID_LENGTH)
            throw new InvalidDataException($"id exceeds {MAX_ID_LENGTH} characters.");

        var parts = id.Split(SEGMENT);
        if (parts.Any(string.IsNullOrEmpty) || parts.Any(part => !part.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == HYPHEN)))
            throw new InvalidDataException("id needs nonempty lowercase ASCII segments containing letters, digits or hyphens.");
    }
}
