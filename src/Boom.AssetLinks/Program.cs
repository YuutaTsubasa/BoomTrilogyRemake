using System.Text.Json;
using System.Xml;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Lyric;

const int SUCCESS = 0, FAILURE = 1;
const string PACK = "pack-share", VERIFY = "verify-share", READ = "read-share";
const string ROAD = "read-lyric-road";
const string OPENING = "read-lyric-opening";
const string LAUNCH_PAD = "read-lyric-launch-pad";
const string CHASE_FILM = "read-lyric-chase-film";
const string CHASE_RINGS = "read-lyric-rings";
const string ARENA = "read-lyric-arena";
const string BATTLE = "read-lyric-battle";
const string COOK_ARENA = "cook-lyric-arena";

return args switch
{
    [VERIFY, var bundle] => Report(bundle, () => Verify(bundle)),
    [READ, var bundle, var id] => Report(bundle, () => Read(bundle, id)),
    [ROAD, var mission, var road] => Report(mission, () => ReadRoad(mission, road)),
    [OPENING, var mission] => Report(mission, () => ReadOpening(mission)),
    [LAUNCH_PAD, var mission, var pad] => Report(mission, () => ReadLaunchPad(mission, pad)),
    [CHASE_FILM, var mission, var movie] => Report(mission, () => ReadChaseFilm(mission, movie)),
    [CHASE_RINGS, var mission, .. var layers] => Report(mission, () => ReadChaseRings(mission, layers)),
    [ARENA, var mission, var movie] => Report(mission, () => ReadArena(mission, movie)),
    [BATTLE, var mission, var movie] => Report(mission, () => ReadBattle(mission, movie)),
    [COOK_ARENA, var root, var recipe] => Report(recipe, () => CookArena(root, recipe)),
    [PACK, var directory, var output] => Pack(directory, output, null),
    [PACK, var directory, var output, var manifest] => Pack(directory, output, manifest),
    [var directory] => Validate(directory),
    _ => Usage()
};

static int Usage()
{
    Console.Error.WriteLine($"Usage: Boom.AssetLinks <recipe directory> | pack-share <recipe directory> <output{ShareBundle.EXTENSION}> [share.json] | verify-share <bundle> | read-share <bundle> <id> | read-lyric-road <mission.xml> <road name> | read-lyric-opening <mission.xml>");
    Console.Error.WriteLine("Chase launch pads: read-lyric-launch-pad <mission.xml> <pad name>");
    Console.Error.WriteLine("Chase movie cues: read-lyric-chase-film <mission.xml> <movie name>");
    Console.Error.WriteLine("Chase rings: read-lyric-rings <mission.xml> <layer name> [more layers]");
    Console.Error.WriteLine("Arena opening: read-lyric-arena <mission.xml> <preceding movie>");
    Console.Error.WriteLine("Arena battle: read-lyric-battle <mission.xml> <preceding movie>");
    Console.Error.WriteLine("Arena collision: cook-lyric-arena <extracted archive root> <recipe>");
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

static void ReadLaunchPad(string mission, string name)
{
    using var input = File.OpenRead(mission);
    var pad = CryLaunchPadImporter.Read(input, name);
    using var output = Console.OpenStandardOutput();
    pad.Write(output);
}

static void ReadChaseFilm(string mission, string movie)
{
    using var input = File.OpenRead(mission);
    var cue = CryChaseFilmImporter.Read(input, movie);
    using var output = Console.OpenStandardOutput();
    cue.Write(output);
}

static void ReadChaseRings(string mission, string[] layers)
{
    using var input = File.OpenRead(mission);
    var rings = CryChaseRingImporter.Read(input, layers);
    using var output = Console.OpenStandardOutput();
    rings.Write(output);
}

static void ReadArena(string mission, string movie)
{
    using var input = File.OpenRead(mission);
    var plan = CryArenaImporter.Read(input, movie);
    using var output = Console.OpenStandardOutput();
    plan.Write(output);
}

static void ReadBattle(string mission, string movie)
{
    using var input = File.OpenRead(mission);
    var plan = CryBattleImporter.Read(input, movie);
    using var output = Console.OpenStandardOutput();
    plan.Write(output);
}

static void CookArena(string root, string recipe)
{
    using var input = File.OpenRead(recipe);
    var terrain = ArenaTerrainCook.Read(root, input);
    using var output = Console.OpenStandardOutput();
    terrain.Write(output);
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
