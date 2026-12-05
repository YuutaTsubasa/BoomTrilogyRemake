using System.Diagnostics.CodeAnalysis;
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
    private const string READ = "read-share";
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
    public void PacksAndVerifiesApprovedOriginalWithoutRecipes()
    {
        const string VERIFY = "verify-share";
        var links = _directory.CreateSubdirectory(RECIPES).FullName;
        CheckProcess.Dotnet(_directory.FullName, APP, PACK, links, Output, Manifest).ExpectExit(SUCCESS);
        CheckProcess.Dotnet(_directory.FullName, APP, VERIFY, Output).ExpectExit(SUCCESS);
        using var reader = new ShareBundleReader(Output);
        CollectionAssert.AreEqual(File.ReadAllBytes(Source), reader.ReadOriginal(ID));
    }

    [TestMethod]
    public void ReadsFromBundleAfterSourceIsRemoved()
    {
        _Pack().ExpectExit(SUCCESS);
        var expected = File.ReadAllBytes(Source);
        File.Delete(Source);
        using var reader = new ShareBundleReader(Output);
        var bytes = reader.ReadOriginal(ID);
        CollectionAssert.AreEqual(expected, bytes);
        Array.Clear(bytes);
        CollectionAssert.AreEqual(expected, reader.ReadOriginal(ID));
        var result = CheckProcess.Dotnet(_directory.FullName, APP, READ, Output, ID);
        result.ExpectExit(SUCCESS);
        Assert.AreEqual(PAYLOAD, result.Output);
    }

    [TestMethod]
    [DataRow("ui.missing")]
    [DataRow("rol.icon")]
    [DataRow("../ui/label")]
    public void UnavailableAssetWritesOnlyADiagnostic(string id)
    {
        _Pack().ExpectExit(SUCCESS);
        var result = CheckProcess.Dotnet(_directory.FullName, APP, READ, Output, id);
        result.ExpectExit(FAILURE);
        Assert.AreEqual(string.Empty, result.Output);
        Assert.Contains(id, result.Error);
    }

    [TestMethod]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP016", Justification = "The check disposes early on purpose to test what happens after Dispose.")]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP017", Justification = "The check disposes early on purpose to test what happens after Dispose.")]
    public void OptionalReadsDistinguishMissingAssetsFromInvalidIds()
    {
        const string UNKNOWN = "ui.missing", RECIPE = "rol.icon", INVALID = "../ui";
        _Pack().ExpectExit(SUCCESS);
        using var reader = new ShareBundleReader(Output);
        Assert.IsFalse(reader.TryReadOriginal(UNKNOWN, out var missing));
        Assert.IsNull(missing);
        Assert.IsFalse(reader.TryReadOriginal(RECIPE, out _));
        Assert.ThrowsExactly<InvalidDataException>(() => reader.TryReadOriginal(INVALID, out _));
        reader.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => reader.TryReadOriginal(UNKNOWN, out _));
    }

    [TestMethod]
    public void ConcurrentReadsReturnTheSameVerifiedBytes()
    {
        const int START = 0, READS = 48, WORKERS = 4;
        _Pack().ExpectExit(SUCCESS);
        var expected = File.ReadAllBytes(Source);
        using var reader = new ShareBundleReader(Output);
        Parallel.For(START, READS, new ParallelOptions { MaxDegreeOfParallelism = WORKERS }, i =>
        {
            Assert.IsTrue(reader.TryReadOriginal(ID, out var bytes));
            CollectionAssert.AreEqual(expected, bytes);
        });
    }

    [TestMethod]
    public void ChangedPayloadWritesNoBytes()
    {
        const byte SPACE = 0x20;
        _Pack().ExpectExit(SUCCESS);
        using (var archive = ZipFile.Open(Output, ZipArchiveMode.Update))
        using (var content = archive.GetEntry(ENTRY)!.Open())
            content.WriteByte(SPACE);
        var result = CheckProcess.Dotnet(_directory.FullName, APP, READ, Output, ID);
        result.ExpectExit(FAILURE);
        Assert.AreEqual(string.Empty, result.Output);
        Assert.Contains(ENTRY, result.Error);
    }

    [TestMethod]
    public void ReadingOneAssetChecksItsOwnDigest()
    {
        const string ICON = "ui.icon", FILE = "icon.png";
        const string PIXEL = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jh1sAAAAASUVORK5CYII=";
        const byte SPACE = 0x20;
        var pixel = Convert.FromBase64String(PIXEL);
        File.WriteAllBytes(Path.Combine(_directory.FullName, ORIGINAL, UI, FILE), pixel);
        File.WriteAllText(Manifest, JsonSerializer.Serialize(new
        {
            version = VERSION, items = new Dictionary<string, string> { [ID] = Digest, [ICON] = Convert.ToHexString(SHA256.HashData(pixel)) }
        }));
        _Pack().ExpectExit(SUCCESS);
        using (var archive = ZipFile.Open(Output, ZipArchiveMode.Update))
        using (var label = archive.GetEntry(ENTRY)!.Open())
            label.WriteByte(SPACE);
        using var reader = new ShareBundleReader(Output);
        CollectionAssert.AreEqual(pixel, reader.ReadOriginal(ICON));
        Assert.ThrowsExactly<InvalidDataException>(() => reader.ReadOriginal(ID));
        Assert.ThrowsExactly<InvalidDataException>(() => reader.TryReadOriginal(ID, out _));
    }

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
    [DataRow("null", "Expected share manifest version")]
    [DataRow("""{"version":1}""", "items")]
    public void ManifestRequiresADocumentAndItsItems(string json, string diagnostic)
    {
        File.WriteAllText(Manifest, json);
        var result = _Pack();
        result.ExpectExit(FAILURE);
        Assert.Contains(diagnostic, result.Error);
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
    [DataRow("label.exe")]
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

    [TestMethod]
    public void LocalBuildFromShareMatchesDirectoryBuildAndPreservesPreviousOutputOnFailure()
    {
        const string RECIPE = "sc.campaign.map.asset.json", COOKED = "sc.campaign.map.json", LOCAL = "pack-local";
        const byte CHANGED = (byte)'?';
        const string BAD_HASH = "SHA-256 mismatch", VERIFY = "verify-local";
        var root = _directory.FullName;
        var recipe = Path.Combine(root, RECIPE);
        var local = Path.Combine(root, LocalBundleReader.DEFAULT_FILE);
        File.Copy(Path.Combine(AppContext.BaseDirectory, RECIPES, RECIPE), recipe);
        File.WriteAllText(Path.Combine(root, COOKED), PAYLOAD);
        CheckProcess.Dotnet(root, APP, PACK, root, Output, Manifest).ExpectExit(SUCCESS);
        CheckProcess.Dotnet(root, APP, LOCAL, root, root, local, Manifest).ExpectExit(SUCCESS);
        var expected = File.ReadAllBytes(local);
        File.Delete(Source);
        File.Delete(Manifest);
        File.Delete(recipe);
        File.Delete(local);
        CheckProcess.Dotnet(root, APP, LOCAL, Output, root).ExpectExit(SUCCESS);
        CheckProcess.Dotnet(root, APP, VERIFY, local).ExpectExit(SUCCESS);
        CollectionAssert.AreEqual(expected, File.ReadAllBytes(local));

        using (var archive = ZipFile.Open(Output, ZipArchiveMode.Update))
        using (var stream = archive.GetEntry(ENTRY)!.Open())
            stream.WriteByte(CHANGED);
        var failed = CheckProcess.Dotnet(root, APP, LOCAL, Output, root);
        failed.ExpectExit(FAILURE);
        Assert.Contains(BAD_HASH, failed.Error);
        CollectionAssert.AreEqual(expected, File.ReadAllBytes(local));
    }

    private void _Approve(string id, int version = VERSION) => File.WriteAllText(Manifest, JsonSerializer.Serialize(new
        { version, items = new Dictionary<string, string> { [id] = Digest } }));

    private CheckProcess _Pack() => CheckProcess.Dotnet(_directory.FullName, APP, PACK,
        Path.Combine(AppContext.BaseDirectory, RECIPES), Output, Manifest);
}
