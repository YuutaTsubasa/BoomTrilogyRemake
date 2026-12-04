using System.IO.Compression;
using System.Text.Json.Nodes;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ShareBundleChecks
{
    private const string PACK = "pack-share", BUNDLE = "boom" + ShareBundle.EXTENSION, INDEX = "catalog.json", PATTERN = "*.asset.json";
    private const string ID = "id", RECIPES = "recipes", MODE = "mode", SHARE = "share", ITEMS = "items", VERSION = "version";
    private const int SUCCESS = 0, FAILURE = 1, SCHEMA = 1;
    private static readonly string LINKS = Path.Combine(AppContext.BaseDirectory, RECIPES);
    private static readonly string APP = Path.Combine(AppContext.BaseDirectory, "Boom.AssetLinks.dll");
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
    private string Output => Path.Combine(_directory.FullName, BUNDLE);

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void CatalogPreservesEveryPublicRecipe()
    {
        _Pack(LINKS).ExpectExit(SUCCESS);
        using var archive = ZipFile.OpenRead(Output);
        var entry = archive.Entries.Single();
        Assert.AreEqual(INDEX, entry.FullName);
        using var stream = entry.Open();
        var catalog = JsonNode.Parse(stream)!;
        Assert.AreEqual(SCHEMA, catalog[VERSION]!.GetValue<int>());
        Assert.AreEqual(SHARE, catalog[MODE]!.GetValue<string>());
        Assert.IsEmpty(catalog[ITEMS]!.AsArray());
        var expected = Directory.GetFiles(LINKS, PATTERN, SearchOption.AllDirectories)
            .Select(file => JsonNode.Parse(File.ReadAllText(file))!)
            .OrderBy(recipe => recipe[ID]!.GetValue<string>(), StringComparer.Ordinal);
        Assert.IsTrue(JsonNode.DeepEquals(new JsonArray(expected.ToArray()), catalog[RECIPES]));
    }

    [TestMethod]
    public void RepackingIgnoresSourceNamesAndUnrelatedFiles()
    {
        const string FIRST = "a.asset.json", LAST = "z.asset.json", NESTED = "zz-moved", EXTRA = "unrelated.bin";
        const string ONE = "sc.campaign.map.asset.json", TWO = "fi.campaign.levels.asset.json";
        var first = Path.Combine(_directory.FullName, FIRST);
        File.Copy(Path.Combine(LINKS, ONE), first);
        File.Copy(Path.Combine(LINKS, TWO), Path.Combine(_directory.FullName, LAST));
        _Pack(_directory.FullName).ExpectExit(SUCCESS);
        var original = File.ReadAllBytes(Output);
        File.Move(first, Path.Combine(_directory.CreateSubdirectory(NESTED).FullName, LAST));
        File.WriteAllBytes(Path.Combine(_directory.FullName, EXTRA), original);
        _Pack(_directory.FullName).ExpectExit(SUCCESS);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(Output));
    }

    [TestMethod]
    public void InvalidRecipePreservesPreviousBundle()
    {
        const string INVALID = "broken.asset.json", EMPTY = "{}";
        _Pack(LINKS).ExpectExit(SUCCESS);
        var previous = File.ReadAllBytes(Output);
        File.WriteAllText(Path.Combine(_directory.FullName, INVALID), EMPTY);
        var check = _Pack(_directory.FullName);
        check.ExpectExit(FAILURE);
        Assert.Contains(INVALID, check.Error);
        CollectionAssert.AreEqual(previous, File.ReadAllBytes(Output));
    }

    [TestMethod]
    public void OtherExtensionsFailBeforeCreatingOutput()
    {
        const string WRONG_EXTENSION = "sample.zip";
        var output = Path.Combine(_directory.FullName, WRONG_EXTENSION);
        var check = CheckProcess.Dotnet(_directory.FullName, APP, PACK, LINKS, output);
        check.ExpectExit(FAILURE);
        Assert.Contains(output, check.Error);
        Assert.Contains(ShareBundle.EXTENSION, check.Error);
        Assert.IsEmpty(_directory.GetFiles());
    }

    [TestMethod]
    [DataRow("null", "Missing share catalog")]
    [DataRow("""{"version":1,"mode":"share","items":[]}""", "recipes")]
    public void CatalogRequiresADocumentAndItsRecipes(string json, string diagnostic)
    {
        const string VERIFY = "verify-share";
        using (var archive = ZipFile.Open(Output, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(archive.CreateEntry(INDEX).Open()))
            writer.Write(json);
        var result = CheckProcess.Dotnet(_directory.FullName, APP, VERIFY, Output);
        result.ExpectExit(FAILURE);
        Assert.Contains(diagnostic, result.Error);
    }

    [TestMethod]
    public void FailedReplacementCleansUpTemporaryArchive()
    {
        _directory.CreateSubdirectory(BUNDLE);
        var check = _Pack(LINKS);
        check.ExpectExit(FAILURE);
        Assert.Contains(Output, check.Error);
        Assert.IsTrue(Directory.Exists(Output));
        Assert.IsEmpty(_directory.GetFiles());
    }

    private CheckProcess _Pack(string directory) => CheckProcess.Dotnet(_directory.FullName, APP, PACK, directory, Output);
}
