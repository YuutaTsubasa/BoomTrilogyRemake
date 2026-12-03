using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class OriginalAssetChecks
{
    private const string PACK = "pack-share", BUNDLE = "boom" + ShareBundle.EXTENSION, MANIFEST = "share.json";
    private const string ORIGINAL = "original", UI = "ui", LABEL = "label.txt", ID = "ui.label", PAYLOAD = "Choose a game";
    private const string INDEX = "catalog.json", ENTRY = "data/ui.label.txt", ITEMS = "items", ASSET_ID = "id";
    private const string FORMAT = "format", TEXT = "txt", LENGTH = "length", SHA = "sha256", RECIPES = "recipes";
    private const int SUCCESS = 0, FAILURE = 1;
    private static readonly string APP = Path.Combine(AppContext.BaseDirectory, "Boom.AssetLinks.dll");
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
    private string Output => Path.Combine(_directory.FullName, BUNDLE);
    private string Source => Path.Combine(_directory.FullName, ORIGINAL, UI, LABEL);
    private string Manifest => Path.Combine(_directory.FullName, MANIFEST);
    private string Digest => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Source)));

    [TestInitialize]
    public void Prepare()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Source)!);
        File.WriteAllText(Source, PAYLOAD);
        _Approve(ID);
    }

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void PackedBytesMatchTheCatalogAndAreReproducible()
    {
        _Pack().ExpectExit(SUCCESS);
        var previous = File.ReadAllBytes(Output);
        using (var archive = ZipFile.OpenRead(Output))
        {
            using var catalog = archive.GetEntry(INDEX)!.Open();
            var item = JsonNode.Parse(catalog)![ITEMS]!.AsArray().Single()!;
            using var data = archive.GetEntry(ENTRY)!.Open();
            Assert.AreEqual(Digest, Convert.ToHexString(SHA256.HashData(data)));
            Assert.AreEqual(Digest, item[SHA]!.GetValue<string>());
            Assert.AreEqual(ID, item[ASSET_ID]!.GetValue<string>());
            Assert.AreEqual(TEXT, item[FORMAT]!.GetValue<string>());
            Assert.AreEqual(new FileInfo(Source).Length, item[LENGTH]!.GetValue<long>());
        }
        _Pack().ExpectExit(SUCCESS);
        CollectionAssert.AreEqual(previous, File.ReadAllBytes(Output));
    }

    [TestMethod]
    public void ChangedContentPreservesThePreviousBundle()
    {
        _Pack().ExpectExit(SUCCESS);
        var previous = File.ReadAllBytes(Output);
        File.AppendAllText(Source, PAYLOAD);
        _Pack().ExpectExit(FAILURE);
        CollectionAssert.AreEqual(previous, File.ReadAllBytes(Output));
    }

    [TestMethod]
    public void MissingFileFails()
    {
        File.Delete(Source);
        _Pack().ExpectExit(FAILURE);
    }

    [TestMethod]
    public void UnlistedFileFails()
    {
        const string EMPTY_MANIFEST = "{}";
        File.WriteAllText(Manifest, EMPTY_MANIFEST);
        _Pack().ExpectExit(FAILURE);
    }

    [TestMethod]
    public void DuplicateIdFails()
    {
        const string SAME_ID = ID + ".json";
        File.Copy(Source, Path.Combine(_directory.FullName, ORIGINAL, SAME_ID));
        _Pack().ExpectExit(FAILURE);
    }

    [TestMethod]
    public void GameNamespaceIsReserved()
    {
        const string GAME_ID = "sc.label", GAME_FILE = GAME_ID + ".txt";
        _Approve(GAME_ID);
        File.Move(Source, Path.Combine(_directory.FullName, ORIGINAL, GAME_FILE));
        _Pack().ExpectExit(FAILURE);
    }

    private void _Approve(string id) => File.WriteAllText(Manifest, JsonSerializer.Serialize(new Dictionary<string, string> { [id] = Digest }));

    private CheckProcess _Pack() => CheckProcess.Dotnet(_directory.FullName, APP, PACK,
        Path.Combine(AppContext.BaseDirectory, RECIPES), Output, Manifest);
}
