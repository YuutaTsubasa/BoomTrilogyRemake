using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Assets.WiiU;
using Boom.Remake.Assets.Handheld;

const int SUCCESS = 0, FAILURE = 1;
if (args is [] or [LocalCommands.HELP])
    LocalCommands.Usage();

const string PACK = "pack-share", VERIFY = "verify-share", READ = "read-share";
const string INSPECT_WUX = "inspect-wux", INSPECT_CCI = "inspect-cci";
const string READ_CCI = "read-cci", IMPORT_CCI_WAV = "import-cci-wav", IMPORT_CCI = "import-cci";

return args switch
{
    [INSPECT_WUX, var image] => Report(image, () => InspectWux(image)),
    [INSPECT_CCI, var card] => Report(card, () => InspectCard(card)),
    [READ_CCI, var card, var entry] => Report(card, () => ReadCard(card, entry)),
    [(IMPORT_CCI or IMPORT_CCI_WAV) and var command, var card, var recipe, var directory] => ImportCard(card, recipe, directory, waveOnly: command == IMPORT_CCI_WAV),
    [VERIFY, var bundle] => Report(bundle, () => Verify(bundle)),
    [LocalCommands.PACK, var directory, var imported, var output] => Pack(directory, output, null, imported),
    [LocalCommands.PACK, var directory, var imported, var output, var manifest] => Pack(directory, output, manifest, imported),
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
    Console.Error.WriteLine($"Usage: Boom.AssetLinks <recipe directory> | pack-share <recipe directory> <output{ShareBundle.EXTENSION}> [share.json] | verify-share <bundle> | read-share <bundle> <id> | inspect-wux <image> | inspect-cci <image> | read-cci <image> <asset path> | import-cci[-wav] <image> <recipe> <output directory>");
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

static void InspectCard(string path)
{
    using var card = File.OpenRead(path);
    var rom = CardRomFs.Read(card);
    Console.WriteLine($"3DS product {rom.ProductCode}, RomFS at {rom.Offset}, {rom.Length} bytes.");
}

static void ReadCard(string path, string entry)
{
    using var reader = new CardAssetReader(path);
    using var output = Console.OpenStandardOutput();
    reader.CopyTo(entry, output);
}

static int ImportCard(string card, string recipe, string directory, bool waveOnly)
{
    AssetLink link = default;
    if (Report(recipe, () => link = CardMediaImport.Recipe(recipe, waveOnly)) == FAILURE)
        return FAILURE;

    Action<Stream>? write = null;
    if (Report(card, () => write = CardMediaImport.Read(card, link)) == FAILURE)
        return FAILURE;

    return Report(directory, () => CardMediaImport.Write(card, recipe, directory, link, write!));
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
