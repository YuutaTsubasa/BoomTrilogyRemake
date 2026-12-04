using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldCampaignMapChecks
{
    private const int EMPTY = 0;
    private const string ROOT = "Root", ISLAND = "Island", NODE = "Node", LINK = "Link", LEVEL = "Level", ID = "Id", TYPE = "Type";
    private const string START = "Origin", DEST = "Port", FIRST = "IsleA", SECOND = "IsleB", NAME = "Stage", PATH = "World/ZoneA", MODE = "hovercraft";
    private const uint ENTRY = 1370141253, PLANE = 1841544888, NEIGHBOR = 2480208637;

    [TestMethod]
    public void ConnectsAnIslandFlightToTheDestinationEntranceAndResolvesHovercraftStage()
    {
        var graph = HandheldCampaignMap.Read(_Script(START), new([new(NAME, PATH)], []), (_, fallback) => fallback, null);
        Assert.AreEqual(START, graph.Start);
        Assert.IsFalse(graph.HasBadges);
        Assert.AreEqual(DEST, graph.Nodes.First().Neighbors.Single());
        var stage = graph.Nodes.Last().Stage!;
        Assert.IsFalse(stage.HasCollision);
        Assert.IsTrue(stage.Playable);
        Assert.AreEqual(PATH, stage.Path);
    }

    [TestMethod]
    public void RejectsAConnectionThatLeavesTheWorldGraph() =>
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldCampaignMap.Read(_Script(PATH), new([new(NAME, PATH)], []), (_, fallback) => fallback, null));

    private static HandheldScriptNode[] _Script(string back)
    {
        var launch = _Node(NODE, [_Attr(ID, START)], _Node(LINK, [new(PLANE, [], SECOND)]));
        var port = _Node(NODE, [_Attr(ID, DEST)], _Node(LEVEL, [_Attr(LEVEL, NAME), _Attr(TYPE, MODE)]), _Node(LINK, [new(NEIGHBOR, [], back)]));
        return [_Node(ROOT, [], _Node(ISLAND, [_Attr(ID, FIRST), new(ENTRY, [], START)], launch), _Node(ISLAND, [_Attr(ID, SECOND), new(ENTRY, [], DEST)], port))];
    }

    private static HandheldScriptNode _Node(string kind, HandheldScriptAttribute[] fields, params HandheldScriptNode[] children) =>
        new(HandheldNameHash.Compute(kind), [.. fields], [.. children]);
    private static HandheldScriptAttribute _Attr(string key, string text) => new(HandheldNameHash.Compute(key), [], text);
}
