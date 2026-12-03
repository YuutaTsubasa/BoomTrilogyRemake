using System.Text.Json;
using Boom.Remake.Assets;

const int SUCCESS = 0, FAILURE = 1;
const string PACK = "pack-share", VERIFY = "verify-share", READ = "read-share";

return args switch
{
    [VERIFY, var bundle] => Report(bundle, () => Verify(bundle)),
    [READ, var bundle, var id] => Report(bundle, () => Read(bundle, id)),
    [PACK, var directory, var output] => Pack(directory, output, null),
    [PACK, var directory, var output, var manifest] => Pack(directory, output, manifest),
    [LocalCommands.PACK, var directory, var imported, var output] => Pack(directory, output, null, imported),
    [LocalCommands.PACK, var directory, var imported, var output, var manifest] => Pack(directory, output, manifest, imported),
    [LocalCommands.VERIFY, var path] => Report(path, () => LocalCommands.Verify(path)),
    [LocalCommands.READ, var path, var id] => Report(path, () => LocalCommands.Read(path, id)),
    [var directory] => Validate(directory),
    _ => Usage()
};

static int Usage()
{
    Console.Error.WriteLine($"Usage: Boom.AssetLinks <recipe directory> | pack-share <recipe directory> <output{ShareBundle.EXTENSION}> [share.json] | verify-share <bundle> | read-share <bundle> <id>");
    Console.Error.WriteLine("Boom.AssetLinks pack-local <recipe directory> <imported directory> <output.assets.zip> [share.json] | verify-local <bundle> | read-local <bundle> <id>");
    return FAILURE;
}

static int Validate(string directory)
{
    return Recipes(directory, links =>
    {
        Console.WriteLine($"Validated {links.Length} asset links.");
        return SUCCESS;
    });
}

static int Pack(string directory, string output, string? manifest, string? imported = null)
{
    return Recipes(directory, links =>
    {
        OriginalAsset[] originals = [];
        if (manifest != null && Report(manifest, () => originals = OriginalAsset.Load(manifest)) == FAILURE)
            return FAILURE;

        return Report(output, () =>
        {
            AssetBundleWriter.Write(output, links, originals, imported);
            Console.WriteLine($"Packed {links.Length} asset links into {output}.");
        });
    });
}

static void Verify(string bundle)
{
    using var reader = new ShareBundleReader(bundle);
    var catalog = reader.VerifyAll();
    Console.WriteLine($"Verified {bundle} (recipes: {catalog.Recipes.Length}, original assets: {catalog.Items.Length}).");
}

static void Read(string bundle, string id)
{
    using var reader = new ShareBundleReader(bundle);
    var bytes = reader.ReadOriginal(id);
    using var output = Console.OpenStandardOutput();
    output.Write(bytes);
}

static int Recipes(string directory, Func<AssetLink[], int> run)
{
    if (!Directory.Exists(directory))
        return Usage();

    AssetLink[] links = [];
    if (Report(directory, () => links = RecipeDirectory.Read(directory)) == FAILURE)
        return FAILURE;

    return run(links);
}

static int Report(string source, Action action)
{
    try
    {
        action();
        return SUCCESS;
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
    {
        Console.Error.WriteLine($"{source}: {ex.Message}");
        return FAILURE;
    }
}
