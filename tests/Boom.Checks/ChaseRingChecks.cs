using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseRingChecks
{
    private const string LAYER = "track", RING = "on track", MISSING = "missing", NEXT_LEVEL = "next level", FIRST_ID = "#2", ARENA_ID = "#5";
    private const int START = 0, ONE = 1;
    private const float X = 6, Y = 4, REACH = 1.8f, MISS = 1.81f;
    private const string MISSION = """
        <Mission>
          <Entity EntityId="1" EntityClass="Parent" Pos="6,0,0" Scale="2,2,2"/>
          <Entity EntityId="2" EntityClass="brbRing" Name="on track" Layer="track" ParentId="1" Pos="0,2,0"/>
          <Entity EntityId="3" EntityClass="brbRing" Name="hidden" Layer="track" HiddenInGame="1"/>
          <Entity EntityId="4" EntityClass="brbRing" Name="disabled" Layer="track"><Properties b_collectible="0"/></Entity>
          <Entity EntityId="5" EntityClass="brbRing" Name="next level" Layer="arena"/>
        </Mission>
        """;

    [TestMethod]
    public void OnlyVisibleCollectibleRingsInTheRequestedLayersCanBePickedUp()
    {
        using var mission = new MemoryStream(Encoding.UTF8.GetBytes(MISSION));
        var field = CryChaseRingImporter.Read(mission, [LAYER]);
        Assert.AreEqual(ONE, field.Items.Length);
        var position = new Vector3(X, Y, START);
        Assert.AreEqual(new ChaseRing(RING, position), field.Items.Single());
        using var cooked = new MemoryStream();
        field.Write(cooked);
        cooked.Position = START;
        var restored = ChaseRings.Read(cooked);
        var empty = ImmutableSortedSet.Create<string>(StringComparer.Ordinal);
        Assert.IsTrue(restored.Collect(position + Vector3.UnitZ * MISS, empty).IsEmpty);
        var collected = restored.Collect(position + Vector3.UnitZ * REACH, empty);
        Assert.IsTrue(collected.SetEquals([RING]));
        Assert.IsTrue(restored.Collect(position, collected).SetEquals([RING]));
        Assert.IsTrue(empty.IsEmpty);
    }

    [TestMethod]
    public void AWholeLevelKeepsEveryLayersRingsApartByEntity()
    {
        using var mission = new MemoryStream(Encoding.UTF8.GetBytes(MISSION.Replace(NEXT_LEVEL, RING, StringComparison.Ordinal)));
        var level = CryChaseRingImporter.Level(mission);

        CollectionAssert.AreEquivalent(new[] { RING + FIRST_ID, RING + ARENA_ID }, level.Items.Select(ring => ring.Name).ToArray());
    }

    [TestMethod]
    public void AnUnknownLayerAndRepeatedRingIdentifiersHaveClearErrors()
    {
        using var mission = new MemoryStream(Encoding.UTF8.GetBytes(MISSION));
        Assert.ThrowsExactly<InvalidDataException>(() => CryChaseRingImporter.Read(mission, [MISSING]));
        var ring = new ChaseRing(RING, Vector3.Zero);
        Assert.ThrowsExactly<InvalidDataException>(() => new ChaseRings([ring, ring]));
    }
}
