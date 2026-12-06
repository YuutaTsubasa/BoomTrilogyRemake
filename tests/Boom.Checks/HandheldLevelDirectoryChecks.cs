using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldLevelDirectoryChecks
{
    private const string LEVEL = "Level", NAME = "Name", PATH = "Path", ONE = "Start", TWO = "Alternate";
    private const string PLAYABLE = "Island/ZoneA", UI = "Frontend/Room", NO_COLLISION = "Other/Area", UNSAFE = "../Outside";
    private const int EMPTY = 0;
    private const int FAILURE = 1;
    private const string CARD = "card.cci", RECIPE = "levels.asset.json", OUTPUT = "imported";
    private const string FILE = "LevelList.xmb", FOLDER = "Scripts", EMPTY_XMLB = "584d4c42040000004e3344531400000000000000";
    private const string ID_SUFFIX = ".test.levels", RESULT_SUFFIX = ID_SUFFIX + ".json", APP = "Boom.AssetLinks.dll";
    private const string CCI = "import-cci", WAVE_ONLY = "import-cci-wav";
    private const string GAME_TOKEN = "@game@";
    private const string JSON = $$$"""{"version":1,"id":"{{{GAME_TOKEN}}}{{{ID_SUFFIX}}}","game":"{{{GAME_TOKEN}}}","kind":"level-index","source":"/{{{FOLDER}}}/{{{FILE}}}","format":"json","parameters":{}}""";

    [TestMethod]
    public void RetainsAliasesAndConsultsCollisionOnlyForDistinctStagePaths()
    {
        var checkedPaths = new List<string>();
        var directory = HandheldLevelDirectory.Read([_Root(_Row(ONE, PLAYABLE), _Row(TWO, PLAYABLE), _Row(ONE, UI), _Row(TWO, NO_COLLISION))], p =>
        {
            checkedPaths.Add(p);
            return p == PLAYABLE;
        });
        CollectionAssert.AreEqual(new[] { PLAYABLE, NO_COLLISION }, checkedPaths);
        CollectionAssert.AreEqual(new[] { PLAYABLE }, directory.StagePaths);
        CollectionAssert.AreEqual(new[] { ONE, TWO, ONE, TWO }, directory.Entries.Select(e => e.Name).ToArray());
    }

    [TestMethod]
    public void RejectsPathsOutsideTheLevelDirectory() =>
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldLevelDirectory.Read([_Root(_Row(ONE, UNSAFE))], _ => true));

    [TestMethod]
    [DataRow("sc", "CTR-P-BSYE")]
    [DataRow("fi", "CTR-P-BS6E")]
    public void ImportsTheLevelRecipeThroughTheCardCommand(string game, string product)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, RECIPE), JSON.Replace(GAME_TOKEN, game, StringComparison.Ordinal));
            File.WriteAllBytes(Path.Combine(directory.FullName, CARD),
                CardFilesFixture.Image(product, FOLDER, (FILE, Convert.FromHexString(EMPTY_XMLB))));
            Run(WAVE_ONLY).ExpectExit(FAILURE);
            Run(CCI).ExpectExit(EMPTY);
            var result = File.ReadAllText(Path.Combine(directory.FullName, OUTPUT, game + RESULT_SUFFIX));
            var levels = System.Text.Json.JsonSerializer.Deserialize<HandheldLevelDirectory>(result,
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            Assert.IsEmpty(levels.Entries);
            Assert.IsEmpty(levels.StagePaths);
        }
        finally
        {
            directory.Delete(recursive: true);
        }

        CheckProcess Run(string command) => CheckProcess.Dotnet(directory.FullName, Path.Combine(AppContext.BaseDirectory, APP),
            command, CARD, RECIPE, OUTPUT);
    }

    private static HandheldScriptNode _Root(params HandheldScriptNode[] rows) => new(EMPTY, [], [.. rows]);
    private static HandheldScriptNode _Row(string name, string path) => new(HandheldNameHash.Compute(LEVEL),
        [new(HandheldNameHash.Compute(NAME), [], name), new(HandheldNameHash.Compute(PATH), [], path)], []);
}
