using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class HandheldSceneLayoutChecks
{
    private const string CARD = "scene.cci", IMPORTED = "imported", LINKS = "links", BUNDLE = "scene.boomassets";
    private const string LEVELS = "Levels", COMBINED = "All_Combined.asan.cooked", GLB_SUFFIX = ".glb", LINK_SUFFIX = ".asset.json";
    private const string IMPORT = "import-cci", WAV_ONLY = "import-cci-wav", PACK = "pack-local";
    private const string CRYSTAL = "sc", FIRE = "fi", CRYSTAL_CARD = "CTR-P-BSYE", FIRE_CARD = "CTR-P-BS6E";
    private const string ID_SUFFIX = ".scene.fixture", CARD_MISMATCH = "does not match recipe", UNRESOLVED = "skipped 1 unresolved placements.";

    private const string ID_TOKEN = "@id@", GAME_TOKEN = "@game@";
    private const string RECIPE = """{"version":1,"id":"@id@","game":"@game@","kind":"scene","source":"/Levels/All_Combined.asan.cooked","format":"glb","parameters":{}}""";

    [TestMethod]
    [DataRow(CRYSTAL, CRYSTAL_CARD, FIRE_CARD)]
    [DataRow(FIRE, FIRE_CARD, CRYSTAL_CARD)]
    public void ImportsCombinedCardSceneAndPreservesGlbWhenReimportFails(string game, string product, string other)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var id = game + ID_SUFFIX;
            var links = directory.CreateSubdirectory(LINKS).FullName;
            var recipe = Path.Combine(links, id + LINK_SUFFIX);
            _WriteSceneRecipe(recipe, game, id);
            var app = Path.Combine(AppContext.BaseDirectory, APP);
            var card = Path.Combine(directory.FullName, CARD);
            var imported = Path.Combine(directory.FullName, IMPORTED);
            var assets = _SceneAssets(wrapped: true, _Diffuse(DIFFUSE, CardTextureChecks.TextureFixture()));
            byte[] combined = [.. assets, .. _SceneWorld(wrapped: true)];
            File.WriteAllBytes(card, CardFilesFixture.Image(product, LEVELS, (COMBINED, combined)));

            Run(WAV_ONLY).ExpectExit(FAILURE);
            var result = Run(IMPORT);
            result.ExpectExit(START);
            Assert.Contains(UNRESOLVED, result.Error);
            var glb = Path.Combine(imported, id + GLB_SUFFIX);
            var original = File.ReadAllBytes(glb);
            _CheckPackedScene(app, directory.FullName, links, imported, id);

            File.WriteAllBytes(card, CardFilesFixture.Image(other, LEVELS, (COMBINED, combined)));
            var wrongCard = Run(IMPORT);
            wrongCard.ExpectExit(FAILURE);
            Assert.Contains(CARD_MISMATCH, wrongCard.Error);
            File.WriteAllBytes(card, CardFilesFixture.Image(product, LEVELS, (COMBINED, assets)));
            var missingWorld = Run(IMPORT);
            missingWorld.ExpectExit(FAILURE);
            Assert.Contains(BAD_WORLD, missingWorld.Error);
            CollectionAssert.AreEqual(original, File.ReadAllBytes(glb));

            CheckProcess Run(string command) => CheckProcess.Dotnet(directory.FullName, app, command, card, recipe, imported);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static void _WriteSceneRecipe(string path, string game, string id) =>
        File.WriteAllText(path, RECIPE.Replace(ID_TOKEN, id, StringComparison.Ordinal).Replace(GAME_TOKEN, game, StringComparison.Ordinal));

    private static void _CheckPackedScene(string app, string root, string links, string imported, string id)
    {
        var path = Path.Combine(root, BUNDLE);
        CheckProcess.Dotnet(root, app, PACK, links, imported, path).ExpectExit(START);
        using var reader = new LocalBundleReader(path);
        reader.Verify();
        var scene = StaticGlbScene.Read(id, reader.Read(id));
        Assert.HasCount(SECOND + SECOND, scene.Placements);
        Assert.IsNotNull(scene.Materials.Single().DiffusePng);
    }
}
