using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Assets.WiiU;

const int SUCCESS = 0, FAILURE = 1;
if (args is [] or [LocalCommands.HELP])
    LocalCommands.Usage();

const string PACK = "pack-share", VERIFY = "verify-share", READ = "read-share";
const string INSPECT_WUX = "inspect-wux";

return args switch
{
    [INSPECT_WUX, var image] => Report(image, () => InspectWux(image)),
    [VERIFY, var bundle] => Report(bundle, () => Verify(bundle)),
    [LocalCommands.PACK, var directory, var imported] => PackLocal(directory, imported, LocalBundleReader.DEFAULT_FILE),
    [LocalCommands.PACK, var directory, var imported, var output] => PackLocal(directory, imported, output),
    [LocalCommands.PACK, var directory, var imported, var output, var manifest] => PackLocal(directory, imported, output, manifest),
    [LocalCommands.VERIFY, var path] => Report(path, () => LocalCommands.Verify(path)),
    [LocalCommands.READ, var path, var id] => Report(path, () => LocalCommands.Read(path, id)),
    [LocalCommands.PACK or LocalCommands.VERIFY or LocalCommands.READ, ..] => LocalCommands.Usage(),
    [READ, var bundle, var id] => Report(bundle, () => Read(bundle, id)),
    [AwbCommand.LIST, var path] => Report(path, () => AwbCommand.Run(path)),
    [AwbCommand.READ, var path, var wave] => Report(path, () => AwbCommand.Run(path, wave)),
    [AwbCommand.LIST or AwbCommand.READ, ..] => AwbCommand.Usage(),
    [PACK, var directory, var output] => Pack(directory, output, null),
    [PACK, var directory, var output, var manifest] => Pack(directory, output, manifest),
    [var directory] => Validate(directory),
    _ => Usage()
};

static int Usage()
{
    Console.Error.WriteLine($"Usage: Boom.AssetLinks <recipe directory> | pack-share <recipe directory> <output{ShareBundle.EXTENSION}> [share.json] | verify-share <bundle> | read-share <bundle> <id> | inspect-wux <image>");
    return FAILURE;
}

static void InspectWux(string path)
{
    const int PRODUCT_BYTES = 22;
    using var image = new WuxStream(path);
    Span<byte> product = stackalloc byte[PRODUCT_BYTES];
    image.ReadExactly(product);
    var code = System.Text.Encoding.ASCII.GetString(product).TrimEnd(char.MinValue);
    Console.WriteLine($"Wii U product {code}, {image.Length} logical bytes, {image.SectorSize} bytes per sector.");
}

static int PackLocal(string source, string imported, string output, string? manifest = null)
{
    if (!File.Exists(source))
        return Pack(source, output, manifest, imported);

    if (manifest != null)
        return LocalCommands.Usage();

    return Report(output, () => AssetBundleWriter.WriteFromShare(output, source, imported));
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
    OriginalAsset[] originals = [];
    if (manifest != null && Report(manifest, () => originals = OriginalAsset.Load(manifest)) == FAILURE)
        return FAILURE;

    return Recipes(directory, links =>
        Report(output, () =>
        {
            AssetBundleWriter.Write(output, links, originals, imported);
            Console.WriteLine($"Packed {links.Length} asset links into {output}.");
        }), allowEmpty: originals.Any());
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

static int Recipes(string directory, Func<AssetLink[], int> run, bool allowEmpty = false)
{
    if (!Directory.Exists(directory))
        return Usage();

    AssetLink[] links = [];
    if (Report(directory, () => links = RecipeDirectory.Read(directory, allowEmpty)) == FAILURE)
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
