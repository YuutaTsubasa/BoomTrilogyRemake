using System.Text.Json;
using Boom.Remake.Assets;

const int FAILURE = 1;
if (args is not [var directory] || !Directory.Exists(directory))
{
    Console.Error.WriteLine("Usage: Boom.AssetLinks <recipe directory>");
    return FAILURE;
}

var ids = new HashSet<string>(StringComparer.Ordinal);
var current = directory;
try
{
    var paths = Directory.GetFiles(directory, "*.asset.json", SearchOption.AllDirectories);
    Array.Sort(paths, StringComparer.Ordinal);
    Array.ForEach(paths, path =>
    {
        current = path;
        using var stream = File.OpenRead(path);
        var link = JsonSerializer.Deserialize<AssetLink>(stream, AssetLink.JSON) ?? throw new InvalidDataException("Empty recipe.");
        link.Validate();
        if (!ids.Add(link.Id))
            throw new InvalidDataException("Duplicate asset ID " + link.Id);
    });
    if (ids.Count == default)
        throw new InvalidDataException("No *.asset.json recipes found.");
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
{
    Console.Error.WriteLine($"{current}: {ex.Message}");
    return FAILURE;
}
Console.WriteLine($"Validated {ids.Count} asset links.");
return default(int);
