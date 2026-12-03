using System.Text.Json;
using Boom.Remake.Assets;

const int SUCCESS = 0, FAILURE = 1;
const string PATTERN = "*.asset.json";
const string FILE_ERROR = "{0}: {1}", DUPLICATE_ID = "{0}: Duplicate asset ID {1}";

if (args is not [var directory] || !Directory.Exists(directory))
{
    Console.Error.WriteLine("Usage: Boom.AssetLinks <recipe directory>");
    return FAILURE;
}

var ids = new HashSet<string>(StringComparer.Ordinal);
var errors = new List<string>();
try
{
    var paths = Directory.GetFiles(directory, PATTERN, SearchOption.AllDirectories);
    if (!paths.Any())
    {
        Console.Error.WriteLine($"{directory}: No {PATTERN} recipes found.");
        return FAILURE;
    }

    Array.Sort(paths, StringComparer.Ordinal);
    Array.ForEach(paths, CheckFile);
    if (errors.Any())
    {
        errors.ForEach(Console.Error.WriteLine);
        return FAILURE;
    }
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"{directory}: {ex.Message}");
    return FAILURE;
}

Console.WriteLine($"Validated {ids.Count} asset links.");
return SUCCESS;

void CheckFile(string path)
{
    try
    {
        using var stream = File.OpenRead(path);
        var link = JsonSerializer.Deserialize<AssetLink>(stream, AssetLink.JSON);
        link.Validate();
        if (!ids.Add(link.Id))
            errors.Add(string.Format(DUPLICATE_ID, path, link.Id));
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
    {
        errors.Add(string.Format(FILE_ERROR, path, ex.Message));
    }
}
