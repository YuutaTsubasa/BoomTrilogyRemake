using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class TreasurePodBodyChecks
{
    private const string NAME = "box", OTHER = "other";
    private const int START = 0, ONE = 1, TWO = 2, THREE = 3, FOUR = 4, TICK = 41, SHOW = 108;
    private const float REACH = 0.45f;
    private static readonly HashSet<string> EMPTY = [];
    private static readonly TreasurePodBody POD = TreasurePodBody.Place(NAME,
        new(new(-ONE, START, -ONE), new(ONE, TWO, ONE)), Vector3.UnitY, Matrix4x4.Identity, SHOW);

    [TestMethod]
    public void WorldPlacementTransformsShellExtentsAndLocalHomingPoint()
    {
        const int X = 20, Y = 30, Z = -5;
        const float HALF = 0.5f, EPSILON = 0.00001f;
        var world = Matrix4x4.CreateScale(-TWO, THREE, HALF) * Matrix4x4.CreateRotationZ(MathF.PI * HALF)
            * Matrix4x4.CreateTranslation(X, Y, Z);
        var body = TreasurePodBody.Place(NAME, new(new(-ONE, START, -TWO), new(THREE, TWO, FOUR)), Vector3.One, world, SHOW);
        Assert.IsLessThan(EPSILON, Vector3.Distance(new(X - TWO * THREE, Y - TWO * THREE, Z - ONE), body.Bounds.Min));
        Assert.IsLessThan(EPSILON, Vector3.Distance(new(X, Y + TWO, Z + TWO), body.Bounds.Max));
        Assert.IsLessThan(EPSILON, Vector3.Distance(new(X - THREE, Y - TWO, Z + HALF), body.Target));
    }

    [TestMethod]
    public void WalkingBlocksButNeverAwardsAndOnlyTheLockedBoxStopsBlocking()
    {
        Assert.IsTrue(POD.IsIntactOnPlane(START, EMPTY));
        Assert.IsTrue(POD.IsSolid(START, null, EMPTY));
        Assert.IsTrue(POD.IsSolid(START, OTHER, EMPTY));
        Assert.IsFalse(POD.IsSolid(START, NAME, EMPTY));
        Assert.IsNull(POD.Hit(Vector3.Zero, REACH, false, null, TICK, EMPTY));
        Assert.IsNull(POD.Hit(Vector3.Zero, REACH, false, OTHER, TICK, EMPTY));
    }

    [TestMethod]
    public void StrikingAwardsOnceAndOnlyHomingRebounds()
    {
        var impact = new TreasurePodImpact(NAME, TICK + SHOW, false);
        Assert.AreEqual(impact, POD.Hit(Vector3.Zero, REACH, true, null, TICK, EMPTY));
        Assert.AreEqual(impact with { Rebound = true }, POD.Hit(Vector3.Zero, REACH, false, NAME, TICK, EMPTY));
        var collected = new HashSet<string> { NAME };
        Assert.IsNull(POD.Hit(Vector3.Zero, REACH, true, NAME, TICK + ONE, collected));
        Assert.IsFalse(POD.IsIntactOnPlane(START, collected));
        Assert.IsFalse(POD.IsSolid(START, null, collected));
    }

    [TestMethod]
    public void PlayerHeightAndPlaneMarginIncludeContactAtTheBorder()
    {
        var feet = new Vector3(ONE + REACH, -HandheldObstacleBounds.PLAYER_HEIGHT, FOUR);
        Assert.IsNotNull(POD.Hit(feet, REACH, true, null, TICK, EMPTY));
        Assert.IsNull(POD.Hit(feet with { X = MathF.BitIncrement(feet.X) }, REACH, true, NAME, TICK, EMPTY));
        Assert.IsFalse(POD.Bounds.Touches(feet with { Y = -HandheldObstacleBounds.PLAYER_HEIGHT - ONE }, REACH));
        var otherPlane = feet with { Z = MathF.BitIncrement(feet.Z) };
        Assert.IsFalse(POD.IsSolid(otherPlane.Z, null, EMPTY));
        Assert.IsFalse(POD.IsIntactOnPlane(otherPlane.Z, EMPTY));
        Assert.IsNull(POD.Hit(otherPlane, REACH, true, NAME, TICK, EMPTY));
    }
}
