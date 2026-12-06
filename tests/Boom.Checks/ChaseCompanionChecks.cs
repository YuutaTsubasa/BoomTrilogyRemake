using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseCompanionChecks
{
    private const float STEP = .5f, CLOSE = 1e-4f, FAR = 100, CORNER = 6, NONE = 0;
    private const int FIRST = 0, LAST = 1, RUN = 40, MANY = 5000;

    [TestMethod]
    public void TheCompanionRunsTheGapBehindAlongTheLeadersPathAndOneLaneRight()
    {
        var companion = ChaseCompanion.Following();
        Assert.IsNull(companion.Place(Vector3.UnitY));
        Array.ForEach(Enumerable.Range(FIRST, RUN).ToArray(), i => companion.Record(Vector3.UnitY * (i * STEP)));
        var place = companion.Place(Vector3.UnitY)!.Value;
        var leader = (RUN - LAST) * STEP;
        Assert.AreEqual(leader - ChaseCompanion.GAP, place.Feet.Y, CLOSE);
        Assert.AreEqual(ChaseCompanion.LANE, place.Feet.X, CLOSE);
        Assert.AreEqual(NONE, place.Heading, CLOSE);
    }

    [TestMethod]
    public void TheGapFollowsACornerAndExtendsBehindAShortTrail()
    {
        var companion = ChaseCompanion.Following();
        companion.Record(Vector3.Zero);
        var start = companion.Place(Vector3.UnitY)!.Value;
        Assert.AreEqual(-ChaseCompanion.GAP, start.Feet.Y, CLOSE);

        companion.Record(Vector3.UnitY * CORNER);
        companion.Record(new Vector3(STEP, CORNER, NONE));
        var corner = companion.Place(Vector3.UnitX)!.Value;
        Assert.AreEqual(CORNER - (ChaseCompanion.GAP - STEP), corner.Feet.Y, CLOSE);
        Assert.AreEqual(ChaseCompanion.LANE, corner.Feet.X, CLOSE);
    }

    [TestMethod]
    public void ATeleportRestartsTheTrailAndALongRunKeepsItShort()
    {
        var companion = ChaseCompanion.Following();
        companion.Record(Vector3.Zero);
        companion.Record(Vector3.UnitY);
        companion.Record(Vector3.UnitX * FAR);
        var beamed = companion.Place(Vector3.UnitY)!.Value;
        Assert.AreEqual(FAR + ChaseCompanion.LANE, beamed.Feet.X, CLOSE);
        Assert.AreEqual(-ChaseCompanion.GAP, beamed.Feet.Y, CLOSE);

        Array.ForEach(Enumerable.Range(FIRST, MANY).ToArray(), i => companion.Record(Vector3.UnitY * (i * STEP)));
        Assert.AreEqual((MANY - LAST) * STEP - ChaseCompanion.GAP, companion.Place(Vector3.UnitY)!.Value.Feet.Y, CLOSE);
        companion.Reset();
        Assert.IsNull(companion.Place(Vector3.UnitY));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ChaseCompanion(NONE, ChaseCompanion.LANE));
    }
}
