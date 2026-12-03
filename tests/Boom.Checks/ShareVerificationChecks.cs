using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ShareVerificationChecks
{
    private const string VERIFY = "verify-share", INDEX = "catalog.json", ENTRY = "data/ui.label.json", ID = "ui.label";
    private const string VERSION = "version", MODE = "mode", RECIPES = "recipes", ITEMS = "items", ASSET_ID = "id", LENGTH = "length", SHA = "sha256";
    private const string SHARE = "share", FORMAT = "format", JSON = "json", EMPTY = "{}", BUNDLE = "example" + ShareBundle.EXTENSION;
    private const string SOURCE = "source";
    private const int SCHEMA = 1, SUCCESS = 0, FAILURE = 1;
    private static readonly string APP = Path.Combine(AppContext.BaseDirectory, "Boom.AssetLinks.dll");
    private static readonly string RECIPE = Path.Combine(AppContext.BaseDirectory, "recipes", "rol.icon.asset.json");
    private static readonly byte[] CONTENT = System.Text.Encoding.UTF8.GetBytes(EMPTY);
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void OnlyTheBundleIsRequired(bool includeOriginal)
    {
        var catalog = _Catalog();
        if (!includeOriginal)
            catalog[ITEMS]!.AsArray().Clear();
        var result = _Verify(catalog, includeOriginal ? [ENTRY] : []);
        result.ExpectExit(SUCCESS);
        Assert.AreEqual(BUNDLE, _directory.GetFiles().Single().Name);
    }

    [TestMethod]
    [DataRow(VERSION)]
    [DataRow(MODE)]
    [DataRow(RECIPES)]
    [DataRow(SOURCE)]
    [DataRow(ITEMS)]
    [DataRow(ASSET_ID)]
    [DataRow(LENGTH)]
    [DataRow(SHA)]
    public void RejectsInvalidCatalogOrPayload(string change)
    {
        const string INVALID_MODE = "local", RESERVED = "sc.extra", INVALID_SOURCE = "../texture", OTHER_CONTENT = "[]";
        const int UNKNOWN_VERSION = 2;
        var catalog = _Catalog();
        var items = catalog[ITEMS]!.AsArray();
        var recipes = catalog[RECIPES]!.AsArray();
        var item = items.First()!;
        switch (change)
        {
            case VERSION: catalog[VERSION] = UNKNOWN_VERSION; break;
            case MODE: catalog[MODE] = INVALID_MODE; break;
            case RECIPES: recipes.Add(recipes.First()!.DeepClone()); break;
            case SOURCE: recipes.First()![SOURCE] = INVALID_SOURCE; break;
            case ITEMS: items.Add(item.DeepClone()); break;
            case ASSET_ID: item[ASSET_ID] = RESERVED; break;
            case LENGTH: item[LENGTH] = long.MaxValue; break;
            case SHA: item[SHA] = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(OTHER_CONTENT))); break;
        }
        _Verify(catalog, [ENTRY]).ExpectExit(FAILURE);
    }

    [TestMethod]
    [DataRow()]
    [DataRow(ENTRY, ENTRY)]
    [DataRow(ENTRY, INDEX)]
    [DataRow(ENTRY, "../extra")]
    public void RejectsMissingDuplicateOrUnlistedEntries(params string[] entries) =>
        _Verify(_Catalog(), entries).ExpectExit(FAILURE);

    private static JsonObject _Catalog() => new()
    {
        [VERSION] = SCHEMA, [MODE] = SHARE,
        [RECIPES] = new JsonArray(JsonNode.Parse(File.ReadAllText(RECIPE))),
        [ITEMS] = new JsonArray(new JsonObject
        {
            [ASSET_ID] = ID, [FORMAT] = JSON, [LENGTH] = CONTENT.Length, [SHA] = Convert.ToHexString(SHA256.HashData(CONTENT))
        })
    };

    private CheckProcess _Verify(JsonObject catalog, string[] entries)
    {
        var path = Path.Combine(_directory.FullName, BUNDLE);
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            using (var stream = archive.CreateEntry(INDEX).Open())
                System.Text.Json.JsonSerializer.Serialize(stream, catalog);
            Array.ForEach(entries, name =>
            {
                using var stream = archive.CreateEntry(name).Open();
                stream.Write(CONTENT);
            });
        }
        return CheckProcess.Dotnet(_directory.FullName, APP, VERIFY, path);
    }
}
