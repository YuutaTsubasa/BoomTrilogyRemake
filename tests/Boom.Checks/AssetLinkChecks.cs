using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: DoNotParallelize]

namespace Boom.Checks;

[TestClass]
public sealed class AssetLinkChecks
{
    private const int SUCCESS = 0, FAILURE = 1, EXPECTED_ERRORS = 2;
    private const string SUFFIX = ".asset.json", ICON = "rol.icon", EMPTY_OBJECT = "{}";
    private const string FIRST = "a" + SUFFIX, SECOND = "b" + SUFFIX, THIRD = "c" + SUFFIX;
    private const string SOURCE = "source", PARAMETERS = "parameters", SELECTOR = "selector";
    private const string DUPLICATE = ": Duplicate asset ID";
    private static readonly string RECIPES = Path.Combine(AppContext.BaseDirectory, "recipes");
    private static readonly string APP = Path.Combine(AppContext.BaseDirectory, "Boom.AssetLinks.dll");
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void PublicRecipesPass() => _Check(RECIPES).ExpectExit(SUCCESS);

    [TestMethod]
    [DataRow("rol.title.save-slot-atlas", "libs/ui/gfx/start_views_i1.dds")]
    [DataRow("rol.title.logo-atlas", "libs/ui/gfx/start_views_i5.dds")]
    [DataRow("sc.title.sonic-logo", "SonicLogo_C.tga")]
    [DataRow("sc.title.sonic-logo-taglines", "SonicLogoTaglines_C.tga")]
    [DataRow("sc.title.ancient-statues", "AncientStatues_C.tga")]
    [DataRow("sc.title.shine", "ShineA_C.tga")]
    [DataRow("sc.title.caustics", "CausticsA_C.tga")]
    [DataRow("sc.title.matte-white", "MatteWhite_C.tga")]
    [DataRow("sc.title.glow", "GlowA_C.tga")]
    [DataRow("fi.title.sonic-logo", "SonicLogo_C.tga")]
    [DataRow("fi.title.sonic-logo-glow", "SonicLogoGlow_C.tga")]
    [DataRow("fi.title.char-select-fire", "CharSelectFire_C.tga")]
    [DataRow("fi.title.char-select-blizzard", "CharSelectBlizzard_C.tga")]
    [DataRow("fi.title.blue-ring-ui", "BlueRingUI_C.tga")]
    public void TitleAssetSelectsItsExpectedTexture(string id, string selector)
    {
        const string ID = "id";
        var recipe = JsonNode.Parse(_Recipe(id))!;
        Assert.AreEqual(id, recipe[ID]!.GetValue<string>());
        Assert.AreEqual(selector, recipe[PARAMETERS]![SELECTOR]!.GetValue<string>());
    }

    [TestMethod]
    [DataRow("sc.hud.rings", "RingSilhouette_C.tga")]
    [DataRow("sc.hud.portraits", "CharSelect_C.tga")]
    [DataRow("sc.results.icons", "CounterIcons_C.tga")]
    public void AdventureAtlasSelectsItsTextureFromSeasideBeach(string id, string selector)
    {
        const string ID = "id", GAME = "game", KIND = "kind", FORMAT = "format";
        const string SC = "sc", TEXTURE = "texture", PNG = "png";
        const string BEACH = "/Levels/Coast/Beach01/All_Combined.asan.cooked";
        var recipe = JsonNode.Parse(_Recipe(id))!;
        Assert.AreEqual(id, recipe[ID]!.GetValue<string>());
        Assert.AreEqual(SC, recipe[GAME]!.GetValue<string>());
        Assert.AreEqual(TEXTURE, recipe[KIND]!.GetValue<string>());
        Assert.AreEqual(BEACH, recipe[SOURCE]!.GetValue<string>());
        Assert.AreEqual(selector, recipe[PARAMETERS]![SELECTOR]!.GetValue<string>());
        Assert.AreEqual(PNG, recipe[FORMAT]!.GetValue<string>());
    }

    [TestMethod]
    [DataRow("rol", "/content/Sonic_Crytek/Sounds/music.acb", "G00_01_GP_TitleTheme")]
    [DataRow("sc", "/Audio/Music.fev", "Music_Title")]
    [DataRow("fi", "/Audio/Music.fev", "Music_Title")]
    public void TitleMusicSelectsItsGamesTrack(string game, string bank, string track)
    {
        const string TITLE = ".music.title", ID = "id", GAME = "game", KIND = "kind", FORMAT = "format";
        const string SAMPLE = "sample", WAV = "wav";
        var id = game + TITLE;
        var recipe = JsonNode.Parse(_Recipe(id))!;
        Assert.AreEqual(id, recipe[ID]!.GetValue<string>());
        Assert.AreEqual(game, recipe[GAME]!.GetValue<string>());
        Assert.AreEqual(SAMPLE, recipe[KIND]!.GetValue<string>());
        Assert.AreEqual(bank, recipe[SOURCE]!.GetValue<string>());
        Assert.AreEqual(track, recipe[PARAMETERS]![SELECTOR]!.GetValue<string>());
        Assert.AreEqual(WAV, recipe[FORMAT]!.GetValue<string>());
    }

    [TestMethod]
    [DataRow("sc", "Sonic")]
    [DataRow("sc", "Tails")]
    [DataRow("sc", "Knuckles")]
    [DataRow("sc", "Sticks")]
    [DataRow("fi", "Sonic")]
    [DataRow("fi", "Tails")]
    [DataRow("fi", "Knuckles")]
    [DataRow("fi", "Sticks")]
    [DataRow("fi", "Amy")]
    public void PlayableHeroSelectsItsModel(string game, string hero)
    {
        const string ID = "id", GAME = "game", KIND = "kind", FORMAT = "format", SC = "sc";
        const string MODEL = ".model.", HERO = "hero", GLB = "glb";
        const string BEACH = "/Levels/Coast/Beach01/All_Combined.asan.cooked", KODIAK = "/Levels/Kodiak01/ZoneA/All_Combined.asan.cooked";
        var id = game + MODEL + hero.ToLowerInvariant();
        var recipe = JsonNode.Parse(_Recipe(id))!;
        Assert.AreEqual(id, recipe[ID]!.GetValue<string>());
        Assert.AreEqual(game, recipe[GAME]!.GetValue<string>());
        Assert.AreEqual(HERO, recipe[KIND]!.GetValue<string>());
        Assert.AreEqual(game == SC ? BEACH : KODIAK, recipe[SOURCE]!.GetValue<string>());
        Assert.AreEqual(GLB, recipe[FORMAT]!.GetValue<string>());
        Assert.AreEqual(hero, recipe[PARAMETERS]![SELECTOR]!.GetValue<string>());
    }

    [TestMethod]
    public void EmptyDirectoryFails() => _Check(_directory.FullName).ExpectExit(FAILURE);

    [TestMethod]
    [DynamicData(nameof(InvalidRecipes.Cases), typeof(InvalidRecipes))]
    public void InvalidRecipeReportsReason(string id, string change, string reason)
    {
        const string FILE = "invalid" + SUFFIX;
        var recipe = JsonNode.Parse(_Recipe(id))!.AsObject();
        Array.ForEach(JsonNode.Parse(change)!.AsObject().ToArray(), field => recipe[field.Key] = field.Value?.DeepClone());
        _Write(FILE, recipe.ToJsonString());
        var result = _Check(_directory.FullName);
        result.ExpectExit(FAILURE);
        Assert.Contains(FILE, result.Error, StringComparison.Ordinal);
        Assert.Contains(reason, result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [TestMethod]
    [DataRow("null")]
    [DataRow(EMPTY_OBJECT)]
    public void IncompleteSchemaFails(string document)
    {
        _Write(FIRST, document);
        _Check(_directory.FullName).ExpectExit(FAILURE);
    }

    [TestMethod]
    [DataRow("fi.sfx.ring", "/Audio/Global.fsb", "ring_collect_01")]
    [DataRow("sc.sfx.ring", "/Audio/Global.fsb", "ring_collect_01")]
    [DataRow("sc.results.sound.shared.enter", "/Audio/PLAYER_Shared.fsb", "enter_teleporter")]
    [DataRow("sc.results.sound.shared.exit", "/Audio/PLAYER_Shared.fsb", "teleporter")]
    [DataRow("sc.results.sound.sonic.exit", "/Audio/PLAYER_Sonic_Efforts_EN.fsb", "Sonic_jump_03")]
    [DataRow("sc.results.sound.tails.exit-voice", "/Audio/PLAYER_Tails_Efforts_EN.fsb", "Tails_win_01")]
    [DataRow("sc.results.sound.tails.exit-effort", "/Audio/PLAYER_Tails_Efforts_EN.fsb", "Tails_sprintbegin_07")]
    [DataRow("sc.results.sound.knuckles.exit", "/Audio/PLAYER_Knuckles.fsb", "shared_teleporter")]
    [DataRow("sc.results.sound.sticks.exit", "/Audio/PLAYER_Sticks_Efforts_EN.fsb", "Sticks_boomerangthrow_05")]
    public void HandheldEffectSelectsItsPcmSource(string id, string bank, string sample)
    {
        const string ID = "id", KIND = "kind", FORMAT = "format", SAMPLE = "sample", WAV = "wav";
        var recipe = JsonNode.Parse(_Recipe(id))!;
        Assert.AreEqual(id, recipe[ID]!.GetValue<string>());
        Assert.AreEqual(SAMPLE, recipe[KIND]!.GetValue<string>());
        Assert.AreEqual(bank, recipe[SOURCE]!.GetValue<string>());
        Assert.AreEqual(sample, recipe[PARAMETERS]![SELECTOR]!.GetValue<string>());
        Assert.AreEqual(WAV, recipe[FORMAT]!.GetValue<string>());
    }

    [TestMethod]
    public void DuplicatePropertyFails()
    {
        const string VERSION = "\"version\":", REPEATED = "\"version\": 1, \"version\":";
        _Write(FIRST, _Recipe(ICON).Replace(VERSION, REPEATED));
        _Check(_directory.FullName).ExpectExit(FAILURE);
    }

    [TestMethod]
    public void DuplicateInSubdirectoryFails()
    {
        const string NESTED = "sub";
        _Write(FIRST, _Recipe(ICON));
        var nested = _directory.CreateSubdirectory(NESTED);
        File.WriteAllText(Path.Combine(nested.FullName, SECOND), _Recipe(ICON));
        var result = _Check(_directory.FullName);
        result.ExpectExit(FAILURE);
        Assert.Contains(SECOND + DUPLICATE, result.Error);
    }

    [TestMethod]
    [DataRow("rol.title.save-slot-atlas")]
    [DataRow("fi.title.sonic-logo")]
    public void UppercaseExtensionsPass(string id)
    {
        var link = JsonNode.Parse(_Recipe(id))!;
        link[SOURCE] = link[SOURCE]!.GetValue<string>().ToUpperInvariant();
        var options = link[PARAMETERS]!;
        options[SELECTOR] = options[SELECTOR]!.GetValue<string>().ToUpperInvariant();
        _Write(id + SUFFIX, link.ToJsonString());
        _Check(_directory.FullName).ExpectExit(SUCCESS);
    }

    [TestMethod]
    public void FileErrorsUsePathOrder()
    {
        _Write(THIRD, _Recipe(ICON));
        _Write(SECOND, _Recipe(ICON));
        _Write(FIRST, EMPTY_OBJECT);
        var result = _Check(_directory.FullName);
        result.ExpectExit(FAILURE);
        var lines = result.Error.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.HasCount(EXPECTED_ERRORS, lines);
        Assert.Contains(FIRST, lines.First());
        Assert.Contains(THIRD + DUPLICATE, lines.Last());
    }

    [TestMethod]
    [DataRow("Sonic")]
    [DataRow("Tails")]
    [DataRow("Knuckles")]
    [DataRow("Sticks")]
    public void ResultsPerformerHasMatchingActorAndMotion(string hero)
    {
        const string ROOT = "sc.results.", MODEL = ".model", MOTION = ".performance", ID = "id", KIND = "kind";
        const string ACTOR = "igc-actor", PERFORMANCE = "adventure-performance";
        var prefix = ROOT + hero.ToLowerInvariant();
        Check(prefix + MODEL, ACTOR);
        Check(prefix + MOTION, PERFORMANCE);

        void Check(string id, string kind)
        {
            var recipe = JsonNode.Parse(_Recipe(id))!;
            Assert.AreEqual(id, recipe[ID]!.GetValue<string>());
            Assert.AreEqual(kind, recipe[KIND]!.GetValue<string>());
            Assert.AreEqual(hero, recipe[PARAMETERS]![SELECTOR]!.GetValue<string>());
        }
    }

    [TestMethod]
    [DataRow("sc.results.sonic.model", "sc", "/Levels/IGCCharacters/Shadow/All_Combined.asan.cooked", "Shadow")]
    [DataRow("sc.results.sonic.model", "fi", "/Levels/IGCCharacters/Amy_Map/All_Combined.asan.cooked", "Amy")]
    [DataRow("sc.results.teleporter.timeline", "sc", "/Scripts/Actors/Enemies/MorTar/Director.xmb", "MorTar_Destroy")]
    [DataRow("sc.results.teleporter.timeline", "fi", "/Scripts/Actors/Enemies/ChargerA/Director.xmb", "ChargerA_Attack_Collide")]
    public void OtherHandheldActorsAndEventsCanUseTheirOwnArchive(string template, string game, string source, string selector)
    {
        const string ID = "id", GAME = "game", TEST_ID = ".test";
        var recipe = JsonNode.Parse(_Recipe(template))!;
        recipe[ID] = game + TEST_ID;
        recipe[GAME] = game;
        recipe[SOURCE] = source;
        recipe[PARAMETERS]![SELECTOR] = selector;
        _Write(FIRST, recipe.ToJsonString());
        _Check(_directory.FullName).ExpectExit(SUCCESS);
    }

    private void _Write(string filename, string contents) => File.WriteAllText(Path.Combine(_directory.FullName, filename), contents);
    private static CheckProcess _Check(string directory) => CheckProcess.Dotnet(directory, APP, directory);
    private static string _Recipe(string id) => File.ReadAllText(Path.Combine(RECIPES, id + SUFFIX));
}
