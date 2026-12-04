using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CrystalMapNavigationChecks
{
    private const string ROOT = "root", ISLAND = "Island", NODE = "Node", LINK = "Link", FILE = "File", ID = "Id";
    private const string ISLE = "Isle", ENTRY = "Port", SHOP = "Store", CAMERA = "Lens", SPAWN = "Marker", ROAD = "Curve";
    private const string RIGHT = "right", BAD = "missing", PATH = "Levels/Islands/Example/All_Combined.asan.cooked";
    private const uint ENTER = 1370141253, EYE = 2444608160, SONIC = 3001391775, DIRECTION = 1824003935, TARGET = 2480208637, WALK = 2977324530;

    [TestMethod]
    public void PreservesDirectionsOptionalSplinesAndSourceMarkers()
    {
        var island = CrystalMapNavigation.Read(_Script(SHOP), (_, fallback) => fallback).Islands.Single();
        Assert.AreEqual(ENTRY, island.Entrance);
        var start = island.Nodes.First();
        Assert.AreEqual(CAMERA, start.Camera);
        Assert.AreEqual(SPAWN, start.Spawn);
        Assert.AreEqual(ENTRY, start.Title);
        Assert.AreEqual(new CrystalMapLink(RIGHT, SHOP, ROAD, null, null), start.Links.Single());
    }

    [TestMethod]
    public void RejectsMissingDestination() =>
        Assert.ThrowsExactly<InvalidDataException>(() => CrystalMapNavigation.Read(_Script(BAD), (_, fallback) => fallback));

    private static HandheldScriptNode[] _Script(string destination)
    {
        var link = Node(LINK, [new(DIRECTION, [], RIGHT), new(TARGET, [], destination), new(WALK, [], ROAD)]);
        var first = Node(NODE, [Field(ID, ENTRY), new(EYE, [], CAMERA), new(SONIC, [], SPAWN)], link);
        var second = Node(NODE, [Field(ID, SHOP), new(EYE, [], CAMERA), new(SONIC, [], SPAWN)]);
        return [Node(ROOT, [], Node(ISLAND, [Field(ID, ISLE), Field(FILE, PATH), new(ENTER, [], ENTRY)], first, second))];

        static HandheldScriptNode Node(string kind, HandheldScriptAttribute[] fields, params HandheldScriptNode[] children) =>
            new(HandheldNameHash.Compute(kind), [.. fields], [.. children]);
        static HandheldScriptAttribute Field(string key, string text) => new(HandheldNameHash.Compute(key), [], text);
    }
}
