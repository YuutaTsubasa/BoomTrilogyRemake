using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LocalBundleChecks
{
    private const string PACK = "pack-local", VERIFY = "verify-local", READ = "read-local", BUNDLE = "boom.assets.zip";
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
    public void RuntimeReadsByIdAfterInputsRemoved()
    {
        File.Delete(Path.Combine(_directory.FullName, RECIPE));
        File.Delete(Path.Combine(_directory.FullName, PAYLOAD));
        CheckProcess.Dotnet(_directory.FullName, APP, VERIFY, Output).ExpectExit(OK);
        var read = CheckProcess.Dotnet(_directory.FullName, APP, READ, Output, ID);
        read.ExpectExit(OK);
        Assert.AreEqual(CONTENT, read.Output);
        Assert.ThrowsExactly<InvalidDataException>(() => new ShareBundleReader(Output));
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
    [DataRow("missing", "Missing converted asset")]
    [DataRow("format", "format differs")]
    [DataRow("extra", "Game prefix is reserved")]
    [DataRow("digest", "SHA-256 mismatch")]
    public void RejectsInconsistentCatalogs(string change, string diagnostic)
    {
        const string MISSING = "missing", EXTRA = "extra", DIGEST = "digest", XML = "xml", NEW_ID = "sc.unlisted", SHA = "sha256", ID_KEY = "id";
        const int SHA_LENGTH = 64;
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
            }
            index.Delete();
            using var replacement = archive.CreateEntry(INDEX).Open();
            JsonSerializer.Serialize(replacement, catalog);
        }
        var failed = CheckProcess.Dotnet(_directory.FullName, APP, VERIFY, Output);
        failed.ExpectExit(FAILURE);
        Assert.Contains(diagnostic, failed.Error);
    }

    private CheckProcess _Pack() => CheckProcess.Dotnet(_directory.FullName, APP, PACK, _directory.FullName, _directory.FullName, Output);
}
