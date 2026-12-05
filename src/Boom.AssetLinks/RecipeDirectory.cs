using System.Text.Json;

namespace Boom.Remake.Assets;

internal static class RecipeDirectory
{
    public static AssetLink[] Read(string directory, bool allowEmpty)
    {
        const string PATTERN = "*.asset.json";
        var paths = Directory.GetFiles(directory, PATTERN, SearchOption.AllDirectories);
        if (!allowEmpty && !paths.Any())
            throw new InvalidDataException($"No {PATTERN} recipes found.");

        var recipes = new Dictionary<string, AssetLink>(StringComparer.Ordinal);
        var errors = new List<string>();
        Array.Sort(paths, StringComparer.Ordinal);
        Array.ForEach(paths, path => _CheckFile(path, recipes, errors));
        if (errors.Any())
            throw new InvalidDataException(string.Join(Environment.NewLine, errors));

        return recipes.Values.ToArray();
    }

    public static AssetLink ReadFile(string path)
    {
        using var stream = File.OpenRead(path);
        var link = JsonSerializer.Deserialize<AssetLink>(stream, AssetLink.JSON);
        link.Validate();
        return link;
    }

    private static void _CheckFile(string path, Dictionary<string, AssetLink> recipes, List<string> errors)
    {
        const string FILE_ERROR = "{0}: {1}", DUPLICATE_ID = "{0}: Duplicate asset ID {1}";
        try
        {
            var link = ReadFile(path);
            if (!recipes.TryAdd(link.Id, link))
                errors.Add(string.Format(DUPLICATE_ID, path, link.Id));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            errors.Add(string.Format(FILE_ERROR, path, ex.Message));
        }
    }
}
