using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldLevelDirectoryChecks
{
    private const string LEVEL = "Level", NAME = "Name", PATH = "Path", ONE = "Start", TWO = "Alternate";
    private const string PLAYABLE = "Island/ZoneA", UI = "Frontend/Room", NO_COLLISION = "Other/Area", UNSAFE = "../Outside";
    private const int EMPTY = 0;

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

    private static HandheldScriptNode _Root(params HandheldScriptNode[] rows) => new(EMPTY, [], [.. rows]);
    private static HandheldScriptNode _Row(string name, string path) => new(HandheldNameHash.Compute(LEVEL),
        [new(HandheldNameHash.Compute(NAME), [], name), new(HandheldNameHash.Compute(PATH), [], path)], []);
}
