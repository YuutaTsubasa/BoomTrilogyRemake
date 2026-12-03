using System.Text.Json;

namespace Boom.Remake.Assets;

internal sealed record OriginalAsset(string Id, AssetFormat Format, string SourcePath, string Hash)
{
    private const string ORIGINAL = "original", ALL_FILES = "*";
    private const char DOT = '.';
    private static readonly Dictionary<string, AssetFormat> FORMATS = Enum.GetValues<AssetFormat>()
        .ToDictionary(RecipeEnum<AssetFormat>.Name, StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> GAME_IDS = Enum.GetValues<Game>().Select(RecipeEnum<Game>.Name).ToHashSet(StringComparer.Ordinal);

    public static OriginalAsset[] Load(string manifest)
    {
        using var stream = File.OpenRead(manifest);
        var approved = JsonSerializer.Deserialize<Dictionary<string, string>>(stream, AssetLink.JSON)
            ?? throw new InvalidDataException("Expected a map of original asset IDs to SHA-256 hashes.");
        var root = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(manifest))!, ORIGINAL);
        var files = Directory.GetFiles(root, ALL_FILES, new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = false, AttributesToSkip = FileAttributes.ReparsePoint
        });
        var assets = Array.ConvertAll(files, path =>
        {
            var id = Path.ChangeExtension(Path.GetRelativePath(root, path), null).Replace(Path.DirectorySeparatorChar, DOT);
            AssetLink.ValidateId(id);
            if (GAME_IDS.Contains(id.Split(DOT).First()))
                throw new InvalidDataException($"Game prefix is reserved: {id}");

            if (!FORMATS.TryGetValue(Path.GetExtension(path).TrimStart(DOT), out var format))
                throw new InvalidDataException($"Unsupported original asset format: {path}");

            if (!approved.Remove(id, out var hash))
                throw new InvalidDataException($"Unlisted or duplicate original asset: {id}");

            return new OriginalAsset(id, format, path, hash);
        });
        if (approved.Any())
            throw new InvalidDataException($"Missing original assets: {string.Join(", ", approved.Keys)}");

        return assets.OrderBy(asset => asset.Id, StringComparer.Ordinal).ToArray();
    }
}
