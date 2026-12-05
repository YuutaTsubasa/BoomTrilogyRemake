using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LocalBundleChecks
{
    private const string PACK = "pack-local", VERIFY = "verify-local", READ = "read-local", BUNDLE = "boom.boomassets", LEGACY = "boom.assets.zip";
    private const string RECIPES = "recipes", RECIPE = "sc.campaign.map.asset.json", ID = "sc.campaign.map", PAYLOAD = "sc.campaign.map.json";
    private const string CONTENT = "{}", INDEX = "catalog.json", ITEMS = "items", FORMAT = "format";
    private const int OK = 0, FAILURE = 1;
    private static readonly string APP = Path.Combine(AppContext.BaseDirectory, "Boom.AssetLinks.dll");
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
    private string Output => Path.Combine(_directory.FullName, BUNDLE);

    [TestInitialize]
    public void SetUp()
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, RECIPES, RECIPE), Path.Combine(_directory.FullName, RECIPE));
        File.WriteAllText(Path.Combine(_directory.FullName, PAYLOAD), CONTENT);
        _Pack().ExpectExit(OK);
    }

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void LocalBuildUsesOnlyApprovedOriginalWhenRecipesAreEmpty()
    {
        const string ORIGINAL = "original", LABEL = "label", FILE = "label.json", MANIFEST = "share.json";
        const int VERSION = 1;
        var empty = _directory.CreateSubdirectory(RECIPES).FullName;
        var source = Path.Combine(_directory.CreateSubdirectory(ORIGINAL).FullName, FILE);
        var manifest = Path.Combine(_directory.FullName, MANIFEST);
        File.WriteAllText(source, CONTENT);
        var bytes = File.ReadAllBytes(source);
        File.WriteAllText(manifest, JsonSerializer.Serialize(new { version = VERSION,
            items = new Dictionary<string, string> { [LABEL] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)) } }));
        CheckProcess.Dotnet(_directory.FullName, APP, PACK, empty, empty, Output, manifest).ExpectExit(OK);
        using var reader = new LocalBundleReader(Output);
        reader.Verify();
        CollectionAssert.AreEqual(bytes, reader.Read(LABEL));
    }

    [TestMethod]
    public void RuntimeReadsByIdAfterInputsRemoved()
    {
        File.Delete(Path.Combine(_directory.FullName, RECIPE));
        File.Delete(Path.Combine(_directory.FullName, PAYLOAD));
        CheckProcess.Dotnet(_directory.FullName, APP, VERIFY, Output).ExpectExit(OK);
        var read = CheckProcess.Dotnet(_directory.FullName, APP, READ, Output, ID);
        read.ExpectExit(OK);
        Assert.AreEqual(CONTENT, read.Output);
        Assert.ThrowsExactly<InvalidDataException>(() => new ShareBundleReader(Output).Dispose());
    }

    [TestMethod]
    public void StreamsMovieBlocksAndRejectsCorruptedMovieContents()
    {
        const string MOVIE = "sc.movie.intro", RECIPE_NAME = "sc.movie.intro.asset.json", FILE = "sc.movie.intro.mp4";
        const string ENTRY = "data/sc.movie.intro.mp4", ABSENT = "missing.movie";
        const int SIZE = 131077, SEED = 84, START = 0, CORRUPTED = 1;
        var expected = new byte[SIZE];
        new Random(SEED).NextBytes(expected);
        File.Copy(Path.Combine(AppContext.BaseDirectory, RECIPES, RECIPE_NAME), Path.Combine(_directory.FullName, RECIPE_NAME));
        File.WriteAllBytes(Path.Combine(_directory.FullName, FILE), expected);
        _Pack().ExpectExit(OK);
        using (var bundle = new LocalBundleReader(Output))
        {
            using var copy = new MemoryStream();
            Assert.IsFalse(bundle.TryCopyMovieTo(ABSENT, copy));
            Assert.ThrowsExactly<InvalidDataException>(() => bundle.TryCopyMovieTo(ID, copy));
            Assert.AreEqual((long)START, copy.Length);
            Assert.IsTrue(bundle.TryCopyMovieTo(MOVIE, copy));
            CollectionAssert.AreEqual(expected, copy.ToArray());
        }

        using (var zip = ZipFile.Open(Output, ZipArchiveMode.Update))
        using (var data = zip.GetEntry(ENTRY)!.Open())
            data.WriteByte((byte)(expected[START] == CORRUPTED ? START : CORRUPTED));

        using var corrupt = new LocalBundleReader(Output);
        Assert.ThrowsExactly<InvalidDataException>(() => corrupt.TryCopyMovieTo(MOVIE, Stream.Null));
    }

    [TestMethod]
    public void MissingImportedFilePreservesPreviousBundle()
    {
        var original = File.ReadAllBytes(Output);
        File.Delete(Path.Combine(_directory.FullName, PAYLOAD));
        var failed = _Pack();
        failed.ExpectExit(FAILURE);
        Assert.Contains(PAYLOAD, failed.Error);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(Output));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("{\"levels\":[")]
    [DataRow("{} []")]
    public void MalformedJsonPreservesPreviousBundle(string invalid)
    {
        var previous = File.ReadAllBytes(Output);
        File.WriteAllText(Path.Combine(_directory.FullName, PAYLOAD), invalid);
        var failed = _Pack();
        failed.ExpectExit(FAILURE);
        Assert.Contains(ID, failed.Error);
        CollectionAssert.AreEqual(previous, File.ReadAllBytes(Output));
    }

    [TestMethod]
    public void VerifyAndReadRejectInvalidUtf8EvenWithMatchingDigest()
    {
        const string ENTRY = "data/" + PAYLOAD, SHA = "sha256", LENGTH = "length";
        const byte QUOTE = (byte)'"', INVALID_UTF8 = 0xff;
        byte[] invalid = [QUOTE, INVALID_UTF8, QUOTE];
        using (var archive = ZipFile.Open(Output, ZipArchiveMode.Update))
        {
            var index = archive.GetEntry(INDEX)!;
            JsonNode catalog;
            using (var stream = index.Open())
                catalog = JsonNode.Parse(stream)!;
            var item = catalog[ITEMS]!.AsArray().Single()!;
            item[SHA] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(invalid));
            item[LENGTH] = invalid.Length;
            archive.GetEntry(ENTRY)!.Delete();
            using (var stream = archive.CreateEntry(ENTRY).Open())
                stream.Write(invalid);
            index.Delete();
            using var replacement = archive.CreateEntry(INDEX).Open();
            JsonSerializer.Serialize(replacement, catalog);
        }

        using var reader = new LocalBundleReader(Output);
        Assert.Contains(ID, Assert.ThrowsExactly<InvalidDataException>(reader.Verify).Message);
        Assert.Contains(ID, Assert.ThrowsExactly<InvalidDataException>(() => reader.Read(ID)).Message);
    }

    [TestMethod]
    [DataRow("missing", "Missing converted asset")]
    [DataRow("format", "format differs")]
    [DataRow("extra", "Game prefix is reserved")]
    [DataRow("digest", "SHA-256 mismatch")]
    [DataRow("null-item", "$.items[0]")]
    [DataRow("missing-length", "length")]
    public void RejectsInconsistentCatalogs(string change, string diagnostic)
    {
        const string MISSING = "missing", EXTRA = "extra", DIGEST = "digest", XML = "xml", NEW_ID = "sc.unlisted", SHA = "sha256", ID_KEY = "id";
        const int SHA_LENGTH = 64;
        const string NULL_ITEM = "null-item", MISSING_LENGTH = "missing-length", LENGTH = "length";
        const char ZERO = '0';
        using (var archive = ZipFile.Open(Output, ZipArchiveMode.Update))
        {
            var index = archive.GetEntry(INDEX)!;
            JsonNode catalog;
            using (var stream = index.Open())
                catalog = JsonNode.Parse(stream)!;
            var items = catalog[ITEMS]!.AsArray();
            var item = items.Single()!;
            switch (change)
            {
                case MISSING: items.Clear(); break;
                case FORMAT: item[FORMAT] = XML; break;
                case EXTRA: item[ID_KEY] = NEW_ID; break;
                case DIGEST: item[SHA] = new string(ZERO, SHA_LENGTH); break;
                case NULL_ITEM: items.Clear(); items.Add((JsonNode?)null); break;
                case MISSING_LENGTH: item.AsObject().Remove(LENGTH); break;
            }

            index.Delete();
            using var replacement = archive.CreateEntry(INDEX).Open();
            JsonSerializer.Serialize(replacement, catalog);
        }

        var failed = CheckProcess.Dotnet(_directory.FullName, APP, VERIFY, Output);
        failed.ExpectExit(FAILURE);
        Assert.Contains(diagnostic, failed.Error);
    }

    [TestMethod]
    public void MalformedImportedXmlPreservesPreviousBundle()
    {
        const string RECIPE_NAME = "rol.fx.riptide-water-cannon.asset.json", ASSET_ID = "rol.fx.riptide-water-cannon";
        const string PAYLOAD_NAME = ASSET_ID + ".xml", VALID = "<effect><sample /></effect>", INVALID = VALID + "<extra />";
        var payload = Path.Combine(_directory.FullName, PAYLOAD_NAME);
        File.Copy(Path.Combine(AppContext.BaseDirectory, RECIPES, RECIPE_NAME), Path.Combine(_directory.FullName, RECIPE_NAME));
        File.WriteAllText(payload, VALID);
        _Pack().ExpectExit(OK);
        CheckProcess.Dotnet(_directory.FullName, APP, VERIFY, Output).ExpectExit(OK);
        var previous = File.ReadAllBytes(Output);
        File.WriteAllText(payload, INVALID);
        var failed = _Pack();
        failed.ExpectExit(FAILURE);
        Assert.Contains(ASSET_ID, failed.Error);
        CollectionAssert.AreEqual(previous, File.ReadAllBytes(Output));

        using (var archive = ZipFile.Open(Output, ZipArchiveMode.Update))
        {
            var index = archive.GetEntry(INDEX)!;
            JsonNode catalog;
            using (var stream = index.Open())
                catalog = JsonNode.Parse(stream)!;
            const string ID_KEY = "id", SHA = "sha256", LENGTH = "length";
            var item = catalog[ITEMS]!.AsArray().Single(node => node![ID_KEY]!.GetValue<string>() == ASSET_ID)!;
            var bytes = System.Text.Encoding.UTF8.GetBytes(INVALID);
            item[SHA] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
            item[LENGTH] = bytes.Length;
            const string ENTRY = "data/" + PAYLOAD_NAME;
            archive.GetEntry(ENTRY)!.Delete();
            using (var stream = archive.CreateEntry(ENTRY).Open())
                stream.Write(bytes);
            index.Delete();
            using var replacement = archive.CreateEntry(INDEX).Open();
            JsonSerializer.Serialize(replacement, catalog);
        }

        var corrupt = CheckProcess.Dotnet(_directory.FullName, APP, VERIFY, Output);
        corrupt.ExpectExit(FAILURE);
        Assert.Contains(ASSET_ID, corrupt.Error);
    }

    [TestMethod]
    public void DefaultNameAndExplicitLegacyNameProduceIdenticalArchives()
    {
        var expected = File.ReadAllBytes(Output);
        File.Delete(Output);
        CheckProcess.Dotnet(_directory.FullName, APP, PACK, _directory.FullName, _directory.FullName).ExpectExit(OK);
        CollectionAssert.AreEqual(expected, File.ReadAllBytes(Output));
        var legacy = Path.Combine(_directory.FullName, LEGACY);
        CheckProcess.Dotnet(_directory.FullName, APP, PACK, _directory.FullName, _directory.FullName, legacy).ExpectExit(OK);
        CollectionAssert.AreEqual(expected, File.ReadAllBytes(legacy));
        CheckProcess.Dotnet(_directory.FullName, APP, VERIFY, legacy).ExpectExit(OK);
        var read = CheckProcess.Dotnet(_directory.FullName, APP, READ, legacy, ID);
        read.ExpectExit(OK);
        Assert.AreEqual(CONTENT, read.Output);
    }

    private CheckProcess _Pack() => CheckProcess.Dotnet(_directory.FullName, APP, PACK, _directory.FullName, _directory.FullName, Output);
}
