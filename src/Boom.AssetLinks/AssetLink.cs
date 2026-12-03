using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

internal sealed record AssetLink(int Version, string Id, string Game, string Kind, string Source, string Format, ImportOptions Parameters)
{
    public const int SCHEMA = 1;
    private const int MAX_ID = 100;
    public static readonly JsonSerializerOptions JSON = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false
    };

    public static void CheckId(string id)
    {
        if (id.Length <= MAX_ID && id.Split('.').All(part => part.Length > default(int)
            && part.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')))
            return;
        throw new InvalidDataException("Invalid asset ID " + id);
    }

    public void Validate()
    {
        CheckId(Id);
        if (Game is not ("rol" or "sc" or "fi"))
            throw new InvalidDataException("Unknown game " + Game);
        if (Version != SCHEMA || !Id.StartsWith(Game + ".", StringComparison.Ordinal)
            || !Source.StartsWith('/') || Source.Contains('\\') || Source.Contains(':')
            || Source["/".Length..].Split('/').Any(s => s.Length == default || s is "." or ".."))
            throw new InvalidDataException("Invalid asset link " + Id);
        ConversionRules.Validate(this);
    }
}
