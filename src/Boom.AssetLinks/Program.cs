using System.Text.Json;
using System.Xml;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Boom.Remake.Assets.WiiU;

const string COOK_MOTION = "cook-lyric-motion", COOK_HERO = "cook-lyric-hero", COOK_CHARACTER = "cook-lyric-character", COOK_SCENE = "cook-lyric-scene";
const int SUCCESS = 0, FAILURE = 1;
if (args is [] or [LocalCommands.HELP])
    LocalCommands.Usage();

const string PACK = "pack-share", VERIFY = "verify-share", READ = "read-share";
const string ROAD = "read-lyric-road";
const string OPENING = "read-lyric-opening";
const string LAUNCH_PAD = "read-lyric-launch-pad";
const string CHASE_FILM = "read-lyric-chase-film";
const string CHASE_RINGS = "read-lyric-rings", CHECKPOINTS = "read-lyric-checkpoints", CROWNS = "read-lyric-crowns", TUBES = "read-lyric-tubes";
const string ARENA = "read-lyric-arena";
const string BATTLE = "read-lyric-battle";
const string COOK_ARENA = "cook-lyric-arena";
const string CHECK_OPENING_BUNDLE = "check-lyric-opening-bundle";
const string CHECK_OPENING = "check-lyric-opening", COOK_OPENING = "cook-lyric-opening";
const string INSPECT_WUX = "inspect-wux";

const string HELP = "--help";
const string LIST_CRY = "list-cry";
const string READ_CRY = "read-cry";
if (ImportCommands.Run(args) is int importResult)
    return importResult;

return args switch
{
    [INSPECT_WUX, var image] => Report(image, () => InspectWux(image)),
    [COOK_HERO or COOK_CHARACTER, var recipe, var image, var discKey, var commonKey] => Report(recipe, () => WudGame.WithFiles(image, discKey, commonKey,
        reader => CookLinkedMotion(recipe, reader.Read))),
    [COOK_HERO or COOK_CHARACTER, var recipe, var root] => Report(recipe, () => CookLinkedMotion(recipe, DiscDirectory(root))),
    [COOK_SCENE, var recipe, var image, var discKey, var commonKey] => Report(recipe, () => WudGame.WithFiles(image, discKey, commonKey,
        reader => CookScene(recipe, reader.Read))),
    [COOK_SCENE, var recipe, var root] => Report(recipe, () => CookScene(recipe, DiscDirectory(root))),
    [COOK_MOTION, var recipe, var image, var discKey, var commonKey, var rig] => Report(recipe, () => WudGame.WithFiles(image, discKey, commonKey,
        reader => CookLinkedMotion(recipe, reader.Read, rig))),
    [COOK_MOTION, var recipe, var root, var rig] => Report(recipe, () => CookLinkedMotion(recipe, DiscDirectory(root), rig)),
    [COOK_MOTION, var rig, var database] => Report(rig, () => CookMotion(rig, database)),
    [VERIFY, var bundle] => Report(bundle, () => Verify(bundle)),
    [LocalCommands.PACK, var directory, var imported] => PackLocal(directory, imported, LocalBundleReader.DEFAULT_FILE),
    [LocalCommands.PACK, var directory, var imported, var output] => PackLocal(directory, imported, output),
    [LocalCommands.PACK, var directory, var imported, var output, var manifest] => PackLocal(directory, imported, output, manifest),
    [LocalCommands.VERIFY, var path] => Report(path, () => LocalCommands.Verify(path)),
    [LocalCommands.READ, var path, var id] => Report(path, () => LocalCommands.Read(path, id)),
    [LocalCommands.PACK or LocalCommands.VERIFY or LocalCommands.READ, ..] => LocalCommands.Usage(),
    [READ, var bundle, var id] => Report(bundle, () => Read(bundle, id)),
    [ROAD, var mission, var road] => Report(mission, () => ReadRoad(mission, road)),
    [OPENING, var mission] => Report(mission, () => ReadOpening(mission)),
    [LAUNCH_PAD, var mission, var pad] => Report(mission, () => ReadLaunchPad(mission, pad)),
    [CHASE_FILM, var mission, var movie] => Report(mission, () => ReadChaseFilm(mission, movie)),
    [CHASE_RINGS, var mission, .. var layers] => Report(mission, () => ReadChaseRings(mission, layers)),
    [CHECKPOINTS, var mission] => Report(mission, () => LevelListing.Checkpoints(mission)),
    [CROWNS, var mission] => Report(mission, () => LevelListing.Crowns(mission)),
    [TUBES, var mission] => Report(mission, () => LevelListing.Tubes(mission)),
    [ARENA, var mission, var movie] => Report(mission, () => ReadArena(mission, movie)),
    [BATTLE, var mission, var movie] => Report(mission, () => ReadBattle(mission, movie)),
    [COOK_ARENA, var root, var recipe] => Report(recipe, () => CookArena(root, recipe)),
    [CHECK_OPENING, var cooked] => Report(cooked, () => CheckCookedOpening(cooked)),
    [COOK_OPENING, var link, var terrain, var image, var discKey, var commonKey] => Report(link, () => WudGame.WithFiles(image, discKey, commonKey,
        reader => CookLinkedOpening(link, terrain, reader.Read))),
    [COOK_OPENING, var link, var terrain, var root] => Report(link, () => CookLinkedOpening(link, terrain, DiscDirectory(root))),
    [CHECK_OPENING_BUNDLE, var bundle] => Report(bundle, () => CheckOpeningBundle(bundle)),
    [COOK_OPENING, var source, var recipe] => Report(recipe, () => CookOpening(source, recipe)),
    [CHECK_OPENING, var source, var recipe] => Report(recipe, () => CheckOpening(source, recipe)),
    [AwbCommand.LIST, var path] => Report(path, () => AwbCommand.Run(path)),
    [AwbCommand.READ, var path, var wave] => Report(path, () => AwbCommand.Run(path, wave)),
    [AwbCommand.LIST or AwbCommand.READ, ..] => AwbCommand.Usage(),
    [LevelExitCommand.EXITS, var mission] => Report(mission, () => LevelExitCommand.Exits(mission)),
    [LevelExitCommand.ARRIVAL, var mission, var savepoint] => Report(mission, () => LevelExitCommand.Arrival(mission, savepoint)),
    [LevelExitCommand.LINKED, var link, var image, var discKey, var commonKey] => Report(link, () => WudGame.WithFiles(image, discKey, commonKey,
        reader => LevelExitCommand.CookLinked(link, reader.Read))),
    [LevelExitCommand.LINKED, var link, var root] => Report(link, () => LevelExitCommand.CookLinked(link, DiscDirectory(root))),
    [LevelExitCommand.COOK, var archive, var recipe] => Report(recipe, () => LevelExitCommand.Cook(archive, recipe)),
    [LevelExitCommand.ROAM, var stage, var savepoint, var frames] => Report(stage, () => LevelExitCommand.Roam(stage, savepoint, frames)),
    [LevelExitCommand.WORLD, var directory] => Report(directory, () => LevelExitCommand.World(directory)),
    [LevelExitCommand.EXITS or LevelExitCommand.ARRIVAL or LevelExitCommand.COOK or LevelExitCommand.LINKED or LevelExitCommand.ROAM or LevelExitCommand.WORLD, ..] => LevelExitCommand.Usage(),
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
    [var directory] => Validate(directory),
    _ => Help()
};

static int Usage()
{
    Console.Error.WriteLine("Stage character bake: cook-lyric-character <character.asset.json> <disc root | image.wux disc.key common.key>");
    Console.Error.WriteLine("Level scene bake: cook-lyric-scene <scene.asset.json> <disc root | image.wux disc.key common.key> (writes GLB to stdout)");
    Console.Error.WriteLine("Party hero WUX bake: cook-lyric-hero <hero.asset.json> <image.wux> <disc key file> <common key file>");
    Console.Error.WriteLine("Party hero bake: cook-lyric-hero <hero.asset.json> <extracted disc root> (writes GLB to stdout)");
    Console.Error.WriteLine("Animation WUX recipe: cook-lyric-motion <hero.asset.json> <image.wux> <disc key file> <common key file> <bind rig.glb>");
    Console.Error.WriteLine("Animation recipe: cook-lyric-motion <hero.asset.json> <extracted disc root> <bind rig.glb>");
    Console.Error.WriteLine("Animation bake: cook-lyric-motion <bind rig.glb> <source.dba> (writes GLB to stdout)");
    Console.Error.WriteLine($"Usage: Boom.AssetLinks <recipe directory> | pack-share <recipe directory> <output{ShareBundle.EXTENSION}> [share.json] | verify-share <bundle> | read-share <bundle> <id> | inspect-wux <image>");
    Console.Error.WriteLine("Opening geometry: read-lyric-road <mission.xml> <road name> | read-lyric-opening <mission.xml>");
    Console.Error.WriteLine("Chase launch pads: read-lyric-launch-pad <mission.xml> <pad name>");
    Console.Error.WriteLine("Chase movie cues: read-lyric-chase-film <mission.xml> <movie name>");
    Console.Error.WriteLine("Chase rings: read-lyric-rings <mission.xml> <layer name> [more layers]");
    Console.Error.WriteLine("Level checkpoints: read-lyric-checkpoints <mission.xml>");
    Console.Error.WriteLine("Level crowns: read-lyric-crowns <mission.xml>");
    Console.Error.WriteLine("Level tube rides: read-lyric-tubes <mission.xml>");
    Console.Error.WriteLine("Arena opening: read-lyric-arena <mission.xml> <preceding movie>");
    Console.Error.WriteLine("Arena battle: read-lyric-battle <mission.xml> <preceding movie>");
    Console.Error.WriteLine("Arena collision: cook-lyric-arena <level .stream or extracted root> <recipe>");
    Console.Error.WriteLine("Opening stage recipe: cook-lyric-opening <stage.asset.json> <terrain recipe> <disc root | image.wux disc.key common.key>");
    Console.Error.WriteLine("Opening bundle: check-lyric-opening-bundle <local.assets.zip>");
    Console.Error.WriteLine("Offline opening: cook-lyric-opening <level .stream or extracted root> <recipe> | check-lyric-opening <cooked.json>");
    Console.Error.WriteLine("Opening play check: check-lyric-opening <level .stream or extracted root> <recipe>");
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

static void CookLinkedMotion(string recipe, Func<string, ReadOnlyMemory<byte>> source, string? rig = null)
{
    using var input = File.OpenRead(recipe);
    using var output = Console.OpenStandardOutput();
    if (rig == null)
        LyricHeroCook.Bake(input, source, DdsPng.Convert, output, material => Console.Error.WriteLine($"{recipe}: missing material {material}. Using the default surface."));
    else
        LyricMotionRecipe.Bake(input, source, File.ReadAllBytes(rig), output);
}

static void CookScene(string recipe, Func<string, ReadOnlyMemory<byte>> source)
{
    using var input = File.OpenRead(recipe);
    using var output = Console.OpenStandardOutput();
    LyricSceneCook.Bake(input, source, output, asset => Console.Error.WriteLine($"{recipe}: missing {asset}."));
}

static Func<string, ReadOnlyMemory<byte>> DiscDirectory(string root)
{
    const int ROOT_SLASH = 1;
    return path => File.ReadAllBytes(Path.Combine(root, path[ROOT_SLASH..]));
}

static void CookMotion(string rig, string database)
{
    using var output = Console.OpenStandardOutput();
    LyricMotionCook.Write(output, File.ReadAllBytes(rig), File.ReadAllBytes(database));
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

static void CookOpening(string source, string recipe)
{
    using var input = File.OpenRead(recipe);
    using var output = Console.OpenStandardOutput();
    OpeningStageCook.Read(source, input).Write(output);
}

static void CookLinkedOpening(string link, string terrain, Func<string, ReadOnlyMemory<byte>> read)
{
    using var recipe = File.OpenRead(link);
    using var settings = File.OpenRead(terrain);
    using var output = Console.OpenStandardOutput();
    OpeningStageCook.Read(recipe, settings, read).Write(output);
}

static void CheckOpeningBundle(string file)
{
    using var bundle = new LocalBundleReader(file);
    using var data = new MemoryStream(bundle.Read(OpeningStage.ASSET_ID), writable: false);
    var stage = OpeningStage.Read(data);
    var cast = new LyricOpeningCast(bundle.Read);
    var players = stage.Films.Select(f => f.Arrival?.Hero).OfType<string>();
    var enemies = stage.Battle.Opening.Enemies.Concat(stage.Battle.Reinforcements.Enemies).Select(e => e.Kind);
    Array.ForEach(players.Concat(enemies).Distinct(StringComparer.Ordinal).ToArray(), actor =>
    {
        var rig = cast.Find(actor);
        Console.WriteLine($"{actor}: {rig.Bones.Length} joints, {rig.Clips!.Length} clips.");
    });
    OpeningPlayCheck.Run(stage, Console.Out);
}

static void CheckCookedOpening(string file)
{
    using var input = File.OpenRead(file);
    OpeningPlayCheck.Run(OpeningStage.Read(input), Console.Out);
}

static void CheckOpening(string source, string recipe)
{
    using var input = File.OpenRead(recipe);
    OpeningPlayCheck.Run(OpeningStageCook.Read(source, input), Console.Out);
}

static int Recipes(string directory, Func<AssetLink[], int> run, bool allowEmpty = false)
{
    if (!Directory.Exists(directory))
        return Help();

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
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or XmlException)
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
    ImportCommands.Usage();
    Console.Error.WriteLine("Wii U file table: list-fst <decrypted FST file>");
    Console.Error.WriteLine("Wii U CryEngine entries: list-cry <local .stream file>");
    Console.Error.WriteLine("Wii U CryEngine payload: read-cry <local .stream file> <asset name>");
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
    var match = CryArchive.DefaultAssets(entries).Where(entry => entry.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Select(entry => (CryArchiveEntry?)entry).FirstOrDefault()
        ?? throw new FileNotFoundException($"No CryEngine asset named {name}.", name);
    using var output = Console.OpenStandardOutput();
    output.Write(match.Decode().Span);
}
