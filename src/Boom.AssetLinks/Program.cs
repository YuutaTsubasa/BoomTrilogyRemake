using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Assets.WiiU;
using Boom.Remake.Assets.Handheld;

const int SUCCESS = 0, FAILURE = 1;
const string PACK = "pack-share", VERIFY = "verify-share", READ = "read-share";
const string INSPECT_WUX = "inspect-wux", INSPECT_CCI = "inspect-cci";

return args switch
{
    [INSPECT_WUX, var image] => Report(image, () => InspectWux(image)),
    [INSPECT_CCI, var card] => Report(card, () => InspectCard(card)),
    [VERIFY, var bundle] => Report(bundle, () => Verify(bundle)),
    [READ, var bundle, var id] => Report(bundle, () => Read(bundle, id)),
    [PACK, var directory, var output] => Pack(directory, output, null),
    [PACK, var directory, var output, var manifest] => Pack(directory, output, manifest),
    [INSPECT_WUX, var image, var keyFile] => Report(image, () => InspectWux(image, keyFile)),
    [INSPECT_WUX] => WuxUsage(),
    [var directory] => Validate(directory),
    _ => Usage()
};

static int Usage()
{
    Console.Error.WriteLine($"Usage: Boom.AssetLinks <recipe directory> | pack-share <recipe directory> <output{ShareBundle.EXTENSION}> [share.json] | verify-share <bundle> | read-share <bundle> <id> | inspect-wux <image> | inspect-cci <image>");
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

    const int KEY_BYTES = 16;
    using var key = File.OpenRead(keyFile);
    if (key.Length != KEY_BYTES)
        throw new InvalidDataException("Expected a 16-byte disc key file.");

    Span<byte> bytes = stackalloc byte[KEY_BYTES];
    key.ReadExactly(bytes);
    try
    {
        Array.ForEach(WudPartition.Read(image, bytes), partition => Console.WriteLine($"{partition.Name} at {partition.Offset}"));
    }
    finally
    {
        System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);
    }
}

static void InspectCard(string path)
{
    using var card = File.OpenRead(path);
    var rom = CardRomFs.Read(card);
    Console.WriteLine($"3DS product {rom.ProductCode}, RomFS at {rom.Offset}, {rom.Length} bytes.");
}

static int Validate(string directory)
{
    return Recipes(directory, links =>
    {
        Console.WriteLine($"Validated {links.Length} asset links.");
        return SUCCESS;
    });
}

static int Pack(string directory, string output, string? manifest)
{
    return Recipes(directory, links =>
    {
        OriginalAsset[] originals = [];
        if (manifest != null && Report(manifest, () => originals = OriginalAsset.Load(manifest)) == FAILURE)
            return FAILURE;

        return Report(output, () =>
        {
            ShareBundle.Write(output, links, originals);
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

static int WuxUsage()
{
    Console.Error.WriteLine("Usage: inspect-wux <image> [disc-key-file]");
    return FAILURE;
}
