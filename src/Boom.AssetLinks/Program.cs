using System.Text.Json;
using Boom.Remake.Assets;

const int SUCCESS = 0, FAILURE = 1;
const string PATTERN = "*.asset.json", PACK = "pack-share", VERIFY = "verify-share";
const string FILE_ERROR = "{0}: {1}", DUPLICATE_ID = "{0}: Duplicate asset ID {1}";

if (args is [VERIFY, var bundle])
{
    try
    {
        var catalog = ShareBundleReader.Verify(bundle);
        Console.WriteLine($"Verified {bundle} (recipes: {catalog.Recipes.Length}, original assets: {catalog.Items.Length}).");
        return SUCCESS;
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
    {
        Console.Error.WriteLine($"{bundle}: {ex.Message}");
        return FAILURE;
    }
}

var directory = args switch { [var root] => root, [PACK, var root, _] => root, [PACK, var root, _, _] => root, _ => null };
if (directory == null || !Directory.Exists(directory))
{
    Console.Error.WriteLine($"Usage: Boom.AssetLinks <recipe directory> | pack-share <recipe directory> <output{ShareBundle.EXTENSION}> [share.json] | verify-share <bundle>");
    return FAILURE;
}

var recipes = new Dictionary<string, AssetLink>(StringComparer.Ordinal);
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

if (args is [PACK, _, var output, ..])
{
    OriginalAsset[] originals = [];
    if (args is [PACK, _, _, var manifest])
    {
        try
        {
            originals = OriginalAsset.Load(manifest);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            Console.Error.WriteLine($"{manifest}: {ex.Message}");
            return FAILURE;
        }
    }

    try
    {
        ShareBundle.Write(output, recipes.Values, originals);
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
    {
        Console.Error.WriteLine($"{output}: {ex.Message}");
        return FAILURE;
    }

    Console.WriteLine($"Packed {recipes.Count} asset links into {output}.");
    return SUCCESS;
}

Console.WriteLine($"Validated {recipes.Count} asset links.");
return SUCCESS;

void CheckFile(string path)
{
    try
    {
        using var stream = File.OpenRead(path);
        var link = JsonSerializer.Deserialize<AssetLink>(stream, AssetLink.JSON);
        link.Validate();
        if (!recipes.TryAdd(link.Id, link))
            errors.Add(string.Format(DUPLICATE_ID, path, link.Id));
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
    {
        errors.Add(string.Format(FILE_ERROR, path, ex.Message));
    }
}
