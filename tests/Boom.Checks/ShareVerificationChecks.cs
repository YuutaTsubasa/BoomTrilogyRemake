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
    [DataRow(VERSION, "Unsupported catalog version")]
    [DataRow(MODE, "Expected CatalogMode")]
    [DataRow(RECIPES, "Duplicate recipe ID")]
    [DataRow(SOURCE, "source must be")]
    [DataRow(ITEMS, "Duplicate original asset ID")]
    [DataRow(ASSET_ID, "Game prefix is reserved")]
    [DataRow(LENGTH, "byte length")]
    [DataRow(SHA, "SHA-256 mismatch")]
    public void RejectsInvalidCatalogOrPayload(string change, string diagnostic)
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

        _Reject(catalog, diagnostic);
    }

    [TestMethod]
    public void EmptyCatalogHasItsOwnDiagnostic()
    {
        const string MESSAGE = "at least one recipe";
        var catalog = _Catalog();
        catalog[RECIPES]!.AsArray().Clear();
        catalog[ITEMS]!.AsArray().Clear();
        var result = _Verify(catalog, []);
        result.ExpectExit(FAILURE);
        Assert.Contains(MESSAGE, result.Error);
    }

    [TestMethod]
    [DataRow("Ui.label", null, "lowercase ASCII")]
    [DataRow(ID, "abc", "64 hexadecimal digits")]
    [DataRow(ID, "gggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggg", "64 hexadecimal digits")]
    public void RejectsInvalidIdOrDigestBeforeReadingData(string id, string? hash, string diagnostic)
    {
        var catalog = _Catalog();
        var item = catalog[ITEMS]!.AsArray().Single()!;
        item[ASSET_ID] = id;
        if (hash != null)
            item[SHA] = hash;
        _Reject(catalog, diagnostic);
    }

    [TestMethod]
    public void EnforcesCombinedExpandedLimitBeforeReadingPayloads()
    {
        const string SECOND = "ui.second", MESSAGE = "Expanded bundle";
        const long MAX_ASSET = 256L * 1024 * 1024;
        var catalog = _Catalog();
        var items = catalog[ITEMS]!.AsArray();
        var first = items.Single()!;
        first[LENGTH] = MAX_ASSET;
        var second = first.DeepClone();
        second[ASSET_ID] = SECOND;
        items.Add(second);
        _Reject(catalog, MESSAGE);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(65536)]
    [DataRow(131075)]
    public void HashesEmptyWholeAndPartialBlocks(int length)
    {
        var bytes = new byte[length];
        Random.Shared.NextBytes(bytes);
        var catalog = _Catalog();
        var item = catalog[ITEMS]!.AsArray().Single()!;
        item[SHA] = Convert.ToHexString(SHA256.HashData(bytes));
        item[LENGTH] = length;
        _Verify(catalog, [ENTRY], bytes).ExpectExit(SUCCESS);
    }

    private void _Reject(JsonObject catalog, string diagnostic)
    {
        var result = _Verify(catalog, [ENTRY]);
        result.ExpectExit(FAILURE);
        Assert.Contains(diagnostic, result.Error);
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

    private CheckProcess _Verify(JsonObject catalog, string[] entries, byte[]? content = null)
    {
        var path = Path.Combine(_directory.FullName, BUNDLE);
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            using (var stream = archive.CreateEntry(INDEX).Open())
                System.Text.Json.JsonSerializer.Serialize(stream, catalog);
            Array.ForEach(entries, name =>
            {
                using var stream = archive.CreateEntry(name).Open();
                stream.Write(content ?? CONTENT);
            });
        }

        return CheckProcess.Dotnet(_directory.FullName, APP, VERIFY, path);
    }
}
