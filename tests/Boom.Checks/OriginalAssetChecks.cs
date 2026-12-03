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
    private const string ORIGINAL = "original", UI = "ui", LABEL = "label.json", ID = "ui.label", PAYLOAD = """{"action":"Choose a game"}""";
    private const string INDEX = "catalog.json", ENTRY = "data/ui.label.json", ITEMS = "items", ASSET_ID = "id";
    private const string FORMAT = "format", JSON = "json", LENGTH = "length", SHA = "sha256", RECIPES = "recipes";
    private const int SUCCESS = 0, FAILURE = 1, VERSION = 1;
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
            Assert.AreEqual(JSON, item[FORMAT]!.GetValue<string>());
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
        const string EMPTY_MANIFEST = """{"version":1,"items":{}}""";
        File.WriteAllText(Manifest, EMPTY_MANIFEST);
        var check = _Pack();
        check.ExpectExit(FAILURE);
        Assert.Contains(Source, check.Error);
    }

    [TestMethod]
    public void DuplicateIdFails()
    {
        const string SAME_ID = "label.png";
        File.Copy(Source, Path.Combine(_directory.FullName, ORIGINAL, UI, SAME_ID));
        _Pack().ExpectExit(FAILURE);
    }

    [TestMethod]
    public void GameNamespaceIsReserved()
    {
        const string GAME = "sc", GAME_ID = "sc.label";
        _Approve(GAME_ID);
        var folder = Directory.CreateDirectory(Path.Combine(_directory.FullName, ORIGINAL, GAME));
        File.Move(Source, Path.Combine(folder.FullName, LABEL));
        _Pack().ExpectExit(FAILURE);
    }

    [TestMethod]
    [DataRow(".DS_Store")]
    [DataRow("Thumbs.db")]
    [DataRow("desktop.ini")]
    public void DesktopMetadataIsIgnored(string name)
    {
        File.WriteAllText(Path.Combine(_directory.FullName, ORIGINAL, UI, name), PAYLOAD);
        _Pack().ExpectExit(SUCCESS);
    }

    [TestMethod]
    [DataRow("ui.label.json")]
    [DataRow("bad name.json")]
    [DataRow("label.txt")]
    public void RejectedSourceIncludesItsPath(string name)
    {
        var invalid = Path.Combine(_directory.FullName, ORIGINAL, name);
        File.Move(Source, invalid);
        var check = _Pack();
        check.ExpectExit(FAILURE);
        Assert.Contains(invalid, check.Error);
    }

    [TestMethod]
    public void UnknownVersionFails()
    {
        const int FUTURE = VERSION + 1;
        _Approve(ID, FUTURE);
        var check = _Pack();
        check.ExpectExit(FAILURE);
        Assert.Contains(Manifest, check.Error);
    }

    private void _Approve(string id, int version = VERSION) => File.WriteAllText(Manifest, JsonSerializer.Serialize(new
        { version, items = new Dictionary<string, string> { [id] = Digest } }));

    private CheckProcess _Pack() => CheckProcess.Dotnet(_directory.FullName, APP, PACK,
        Path.Combine(AppContext.BaseDirectory, RECIPES), Output, Manifest);
}
