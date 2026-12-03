namespace Boom.Remake.Assets;

internal sealed record OriginalAsset(string Id, AssetFormat Format, string SourcePath, string Hash)
{
    private const string ORIGINAL = "original", ALL_FILES = "*";
    private const char DOT = '.';
    private static readonly HashSet<string> DESKTOP_FILES = new(StringComparer.OrdinalIgnoreCase) { "Thumbs.db", "desktop.ini" };
    private static readonly Dictionary<string, AssetFormat> FORMATS = Enum.GetValues<AssetFormat>()
        .ToDictionary(RecipeEnum<AssetFormat>.Name, StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> GAME_IDS = Enum.GetValues<Game>().Select(RecipeEnum<Game>.Name).ToHashSet(StringComparer.Ordinal);

    public static OriginalAsset[] Load(string manifest)
    {
        var approved = ShareManifest.Read(manifest).Items;
        var root = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(manifest))!, ORIGINAL);
        var files = Directory.GetFiles(root, ALL_FILES, new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = false,
            AttributesToSkip = Boom.Remake.IO.BitHelper.SKIPPED_ASSET_ATTRIBUTES
        });
        var assets = files.Where(path => !DESKTOP_FILES.Contains(Path.GetFileName(path))
            && !Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar).Any(part => part.StartsWith(DOT))).Select(path =>
        {
            var relative = Path.ChangeExtension(Path.GetRelativePath(root, path), null);
            if (relative.Contains(DOT))
                throw new InvalidDataException($"Use folders for ID segments: {path}");

            var id = relative.Replace(Path.DirectorySeparatorChar, DOT);
            try { AssetLink.ValidateId(id); }
            catch (InvalidDataException ex) { throw new InvalidDataException($"{path}: {ex.Message}", ex); }
            if (GAME_IDS.Contains(id.Split(DOT).First()))
                throw new InvalidDataException($"Game prefix is reserved: {path}");

            if (!FORMATS.TryGetValue(Path.GetExtension(path).TrimStart(DOT), out var format))
                throw new InvalidDataException($"Unsupported original asset format: {path}");

            if (!approved.Remove(id, out var hash))
                throw new InvalidDataException($"Unlisted or duplicate original asset {id}: {path}");

            return new OriginalAsset(id, format, path, hash);
        }).OrderBy(asset => asset.Id, StringComparer.Ordinal).ToArray();
        if (approved.Any())
            throw new InvalidDataException($"Missing original assets: {string.Join(", ", approved.Keys)}");

        return assets;
    }
}
