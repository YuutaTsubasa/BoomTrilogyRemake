using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

[method: JsonConstructor]
internal readonly record struct AssetLink(int Version, string Id, Game Game, AssetKind Kind, string Source, AssetFormat Format, ImportOptions Parameters)
{
    private const int SCHEMA = 1, MAX_ID_LENGTH = 100;
    private const char SEGMENT = '.', HYPHEN = '-';
    private static readonly HashSet<string> GAME_IDS = Enum.GetValues<Game>().Select(RecipeEnum<Game>.Name).ToHashSet(StringComparer.Ordinal);

    public static readonly JsonSerializerOptions JSON = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
        Converters = { new RecipeEnum<Game>(), new RecipeEnum<AssetKind>(), new RecipeEnum<AssetFormat>(), new RecipeEnum<ImageFilter>(), new RecipeEnum<CatalogMode>(), new RecipeEnum<PcmEventMode>() }
    };

    public void Validate()
    {
        if (Version != SCHEMA)
            throw new InvalidDataException($"version must be {SCHEMA}.");

        if (IdError(Id) is string error)
            throw new InvalidDataException(error);

        var prefix = RecipeEnum<Game>.Name(Game) + SEGMENT;
        if (!Id.StartsWith(prefix, StringComparison.Ordinal))
            throw new InvalidDataException($"id must start with {prefix}");

        if (!RecipePath.IsDiscPath(Source))
            throw new InvalidDataException("source must be an absolute disc path with no empty or relative segments.");

        ConversionRules.Validate(this);
    }

    public static bool IsReserved(string id) => GAME_IDS.Contains(id.Split(SEGMENT).First());

    public static string? IdError(string id)
    {
        const string BAD_SEGMENTS = "id needs nonempty lowercase ASCII segments containing letters, digits or hyphens.";
        const string TOO_LONG = "id exceeds {0} characters.";
        if (id.Length > MAX_ID_LENGTH)
            return string.Format(TOO_LONG, MAX_ID_LENGTH);

        var parts = id.Split(SEGMENT);
        return parts.Any(string.IsNullOrEmpty) || parts.Any(part => !part.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == HYPHEN))
            ? BAD_SEGMENTS : null;
    }
}
