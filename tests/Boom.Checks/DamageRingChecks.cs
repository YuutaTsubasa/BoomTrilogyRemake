using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class DamageRingChecks
{
    private const int NONE = 0, RIGHT = 1, LEFT = -1, PAIR = 2, THREE = 3, CAP = 4, DELAY = 30, LIFETIME = 300;
    private const float EPSILON = 0.0001f;

    [TestMethod]
    public void PairedFanUsesTheSpeedAndAngleRangesAndMirrorsFacing()
    {
        const float SPEED = 12.5f, FAST = 20f, ANGLE = 25f, DEGREES = 180f;
        var spread = new DamageRingScatter(CAP, new(SPEED, FAST), new(NONE, ANGLE));
        var right = spread.Launch(CAP, RIGHT).ToArray();
        var left = spread.Launch(CAP, LEFT).ToArray();
        Assert.AreEqual(CAP, right.Length);
        Assert.IsLessThan(EPSILON, MathF.Abs(right[NONE].Length() - float.Lerp(SPEED, FAST, RIGHT / (float)PAIR)));
        Assert.IsLessThan(EPSILON, MathF.Abs(right.Last().Length() - FAST));
        Assert.IsLessThan(EPSILON, MathF.Abs(MathF.Atan2(right[PAIR].X, right[PAIR].Y) * DEGREES / MathF.PI - ANGLE));
        Assert.AreEqual(-right[NONE].X, right[RIGHT].X);
        Assert.AreEqual(right[NONE].Y, right[RIGHT].Y);
        Assert.IsTrue(right.Zip(left).All(p => p.First.X == -p.Second.X && p.First.Y == p.Second.Y));
    }

    [TestMethod]
    public void TheHeldAmountCapsAnOddOrEmptyBurst()
    {
        var spread = new DamageRingScatter(CAP, Vector2.One, Vector2.One);
        Assert.AreEqual(CAP, spread.Launch(CAP + THREE, RIGHT).Count());
        Assert.AreEqual(THREE, spread.Launch(THREE, RIGHT).Count());
        Assert.IsFalse(spread.Launch(NONE, RIGHT).Any());
        Assert.IsFalse(spread.Launch(LEFT, RIGHT).Any());
        Assert.IsFalse(new DamageRingScatter(NONE, Vector2.One, Vector2.Zero).Launch(THREE, RIGHT).Any());
    }

    [TestMethod]
    public void PickupUsesCharacterOffsetInThreeDimensionsAndHonorsBothTimingEdges()
    {
        var pickup = new LooseRingPickup(DELAY, LIFETIME, Vector3.UnitY, PAIR);
        var feet = new Vector3(CAP, THREE, PAIR);
        var contact = feet + Vector3.UnitY + Vector3.UnitZ * PAIR;
        Assert.AreEqual(LooseRingContact.Active, pickup.At(DELAY - RIGHT, contact, feet, true));
        Assert.AreEqual(LooseRingContact.Recovered, pickup.At(DELAY, contact, feet, true));
        Assert.AreEqual(LooseRingContact.Active, pickup.At(DELAY, contact with { Z = MathF.BitIncrement(contact.Z) }, feet, true));
        Assert.AreEqual(LooseRingContact.Active, pickup.At(DELAY, contact, feet, false));
        Assert.AreEqual(LooseRingContact.Recovered, pickup.At(LIFETIME - RIGHT, contact, feet, true));
        Assert.AreEqual(LooseRingContact.Expired, pickup.At(LIFETIME, contact, feet, true));
        Assert.AreEqual(LooseRingContact.Expired, pickup.At(LIFETIME + RIGHT, contact, feet, false));
    }

    [TestMethod]
    public void InvalidRangesFailWhenLoadingTheRules()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new DamageRingScatter(LEFT, Vector2.One, Vector2.Zero));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new DamageRingScatter(CAP, new(THREE, PAIR), Vector2.Zero));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new DamageRingScatter(CAP, Vector2.One, new(float.NaN, RIGHT)));
        var scatter = new DamageRingScatter(CAP, Vector2.One, Vector2.Zero);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => scatter.Launch(PAIR, NONE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => scatter.Launch(PAIR, PAIR));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new LooseRingPickup(LIFETIME, DELAY, Vector3.Zero, RIGHT));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new LooseRingPickup(DELAY, LIFETIME, Vector3.Zero, float.NaN));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new LooseRingPickup(DELAY, LIFETIME, Vector3.UnitZ * float.PositiveInfinity, RIGHT));
    }
}
