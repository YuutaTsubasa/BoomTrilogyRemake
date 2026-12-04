using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class FireIceLevelTargetChecks
{
    private const string NAME = "Room", FOLDER = "Island/ZoneB", ABSENT = "Missing", LEVEL = "Level", ID = "Id", NAME_KEY = "Name", PATH_KEY = "Path";
    private const uint RING_TARGET = 1504644722, TIME_TARGET = 3747484206;
    private const int RINGS = 42, ZERO = 0;
    private const float SECONDS = 62.5f;

    [TestMethod]
    public void ResolvesTheSavedPathAndReadsIntegerRingsAndSinglePrecisionSeconds()
    {
        var row = _Row(_Text(ID, NAME), new(RING_TARGET, [.. BitConverter.GetBytes(RINGS)], null), new(TIME_TARGET, [.. BitConverter.GetBytes(SECONDS)], null));
        Assert.AreEqual(new FireIceLevelTargets(RINGS, SECONDS), FireIceLevelTargets.Read([_Root(row)], [_Listing()])[FOLDER]);
        Assert.AreEqual(new FireIceLevelTargets(ZERO, ZERO), FireIceLevelTargets.Read([_Root(_Row(_Text(ID, NAME)))], [_Listing()])[FOLDER]);
    }

    [TestMethod]
    public void MissingPathsRepeatedRecordsAndInvalidNumbersAreRejected()
    {
        var row = _Row(_Text(ID, NAME));
        Assert.ThrowsExactly<InvalidDataException>(() => FireIceLevelTargets.Read([_Root(row, row)], [_Listing()]));
        Assert.ThrowsExactly<InvalidDataException>(() => FireIceLevelTargets.Read([_Root(_Row(_Text(ID, ABSENT)))], [_Listing()]));
        var invalid = _Row(_Text(ID, NAME), new(TIME_TARGET, [.. BitConverter.GetBytes(float.NaN)], null));
        Assert.ThrowsExactly<InvalidDataException>(() => FireIceLevelTargets.Read([_Root(invalid)], [_Listing()]));
    }

    private static HandheldScriptNode _Listing() => _Root(_Row(_Text(NAME_KEY, NAME), _Text(PATH_KEY, FOLDER)));
    private static HandheldScriptAttribute _Text(string key, string value) => new(HandheldNameHash.Compute(key), [], value);
    private static HandheldScriptNode _Root(params HandheldScriptNode[] nodes) => new(ZERO, [], [.. nodes]);
    private static HandheldScriptNode _Row(params HandheldScriptAttribute[] fields) => new(HandheldNameHash.Compute(LEVEL), [.. fields], []);
}
