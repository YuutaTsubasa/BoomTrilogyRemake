using System.Text.Json;
using System.Xml;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Lyric;

const int SUCCESS = 0, FAILURE = 1;
const string PACK = "pack-share", VERIFY = "verify-share", READ = "read-share";
const string ROAD = "read-lyric-road";
const string OPENING = "read-lyric-opening";

return args switch
{
    [VERIFY, var bundle] => Report(bundle, () => Verify(bundle)),
    [READ, var bundle, var id] => Report(bundle, () => Read(bundle, id)),
    [ROAD, var mission, var road] => Report(mission, () => ReadRoad(mission, road)),
    [OPENING, var mission] => Report(mission, () => ReadOpening(mission)),
    [PACK, var directory, var output] => Pack(directory, output, null),
    [PACK, var directory, var output, var manifest] => Pack(directory, output, manifest),
    [var directory] => Validate(directory),
    _ => Usage()
};

static int Usage()
{
    Console.Error.WriteLine($"Usage: Boom.AssetLinks <recipe directory> | pack-share <recipe directory> <output{ShareBundle.EXTENSION}> [share.json] | verify-share <bundle> | read-share <bundle> <id> | read-lyric-road <mission.xml> <road name> | read-lyric-opening <mission.xml>");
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

static void ReadRoad(string mission, string road)
{
    using var input = File.OpenRead(mission);
    var definition = CryRoadImporter.Read(input, road);
    using var output = Console.OpenStandardOutput();
    definition.Write(output);
}

static void ReadOpening(string mission)
{
    using var input = File.OpenRead(mission);
    var opening = CryOpeningImporter.Read(input);
    using var output = Console.OpenStandardOutput();
    opening.Write(output);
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
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or XmlException)
    {
        Console.Error.WriteLine($"{source}: {ex.Message}");
        return FAILURE;
    }
}
