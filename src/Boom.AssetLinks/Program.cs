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

const string HELP = "--help";
const string LIST_CRY = "list-cry";
const string READ_CRY = "read-cry";
const string IMPORT_WUX = "import-wux";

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
    [AcbCommand.LIST, var path] => Report(path, () => AcbCommand.List(path)),
    [PACK, var directory, var output] => Pack(directory, output, null),
    [PACK, var directory, var output, var manifest] => Pack(directory, output, manifest),
    [INSPECT_WUX, var image, var keyFile] => Report(image, () => InspectWux(image, keyFile)),
    [INSPECT_WUX] => WuxUsage(),
    [HELP] => Help(requested: true),
    [FstListing.IMAGE, var image, var key] => Report(image, () => FstListing.PrintImage(image, key)),
    [FstListing.IMAGE, var image, var key, var common] => Report(image, () => FstListing.Game(image, key, common)),
    [FstListing.READ, var image, var key, var common, var entry] => Report(image, () => FstListing.Game(image, key, common, entry)),
    [FstListing.READ, var image, var key, var entry] => Report(image, () => FstListing.Copy(image, key, entry)),
    [FstListing.READ, var image, var key, var partition, var partitionKey, var entry] => Report(image, () => FstListing.Copy(image, key, entry, partition, partitionKey)),
    [FstListing.IMAGE, var image, var key, var partition, var partitionKey] => Report(image, () => FstListing.PrintImage(image, key, partition, partitionKey)),
    [FstListing.COMMAND, var table] => Report(table, () => FstListing.Print(table)),
    [LIST_CRY, var archive] => Report(archive, () => ListCry(archive)),
    [READ_CRY, var archive, var name] => Report(archive, () => ReadCry(archive, name)),
    [IMPORT_WUX, var image, var discKey, var commonKey, var recipe, var directory] =>
        Report(recipe, () => WudMediaImport.Run(image, discKey, commonKey, recipe, directory)),
    [var directory] => Validate(directory),
    _ => Help()
};

static int Usage()
{
    Console.Error.WriteLine($"Usage: Boom.AssetLinks <recipe directory> | pack-share <recipe directory> <output{ShareBundle.EXTENSION}> [share.json] | verify-share <bundle> | read-share <bundle> <id> | inspect-wux <image> | inspect-cci <image> | read-cci <image> <asset path> | import-cci[-wav] <image> <recipe> <output directory>");
    return FAILURE;
}

static void InspectWux(string path, string? keyFile = null)
{
    const int PRODUCT_BYTES = 22;
    using var image = new WuxStream(path);
    Span<byte> product = stackalloc byte[PRODUCT_BYTES];
    image.ReadExactly(product);
    var code = System.Text.Encoding.ASCII.GetString(product).TrimEnd(char.MinValue);
    Console.WriteLine($"Wii U product {code}, {image.Length} logical bytes, {image.SectorSize} bytes per sector.");
    if (keyFile == null)
        return;

    var partitions = WudKeyFile.Read(keyFile, key => WudPartition.Read(image, key));
    Array.ForEach(partitions, partition => Console.WriteLine($"{partition.Name} at {partition.Offset}"));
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

    return Report(directory, () => ImportedAsset.Write(directory, link, write!, card, recipe));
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
        return Help();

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

static int WuxUsage()
{
    Console.Error.WriteLine("Usage: inspect-wux <image> [disc-key-file]");
    return FAILURE;
}

static int Help(bool requested = false)
{
    var status = Usage();
    Console.Error.WriteLine("Wii U file table: list-fst <decrypted FST file>");
    Console.Error.WriteLine("Wii U CryEngine entries: list-cry <local .stream file>");
    Console.Error.WriteLine("Wii U CryEngine payload: read-cry <local .stream file> <asset name>");
    Console.Error.WriteLine("Wii U media import: import-wux <image> <disc key file> <common key file> <texture, music, movie or caption recipe> <output directory>");
    Console.Error.WriteLine("Wii U image file table: list-wux <image> <disc-key-file> [partition partition-key-file]");
    Console.Error.WriteLine("Wii U file data: read-wux <image> <disc-key-file> [partition partition-key-file] <asset path>");
    Console.Error.WriteLine("Wii U game assets: list-wux <image> <disc-key-file> <common-key-file> | read-wux <image> <disc-key-file> <common-key-file> <asset path>");
    return requested ? SUCCESS : status;
}

static void ListCry(string archive)
{
    var entries = CryArchive.Read(File.ReadAllBytes(archive));
    Array.ForEach(entries.ToArray(), entry =>
        Console.WriteLine($"{entry.Variant}\t{entry.Stored.Length}\t{entry.ExpandedLength}\t{entry.Name}"));
}

static void ReadCry(string archive, string name)
{
    var entries = CryArchive.Read(File.ReadAllBytes(archive));
    var match = CryArchive.FindDefault(entries, name);
    using var output = Console.OpenStandardOutput();
    output.Write(match.Decode().Span);
}
