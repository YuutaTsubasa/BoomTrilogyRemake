using System.Text.Json;
using Boom.Remake.Assets;

const int SUCCESS = 0, FAILURE = 1;
const string PATTERN = "*.asset.json";

if (args is not [var directory] || !Directory.Exists(directory))
{
    Console.Error.WriteLine("Usage: Boom.AssetLinks <recipe directory>");
    return FAILURE;
}

var ids = new HashSet<string>(StringComparer.Ordinal);
try
{
    var paths = Directory.GetFiles(directory, PATTERN, SearchOption.AllDirectories);
    if (!paths.Any())
    {
        Console.Error.WriteLine($"{directory}: No {PATTERN} recipes found.");
        return FAILURE;
    }

    var error = paths.Order(StringComparer.Ordinal).Select(CheckFile).FirstOrDefault(message => message != null);
    if (error != null)
    {
        Console.Error.WriteLine(error);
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

string? CheckFile(string path)
{
    try
    {
        using var stream = File.OpenRead(path);
        var link = JsonSerializer.Deserialize<AssetLink>(stream, AssetLink.JSON);
        link.Validate();
        return ids.Add(link.Id) ? null : $"{path}: Duplicate asset ID {link.Id}";
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
    {
        return $"{path}: {ex.Message}";
    }
}
