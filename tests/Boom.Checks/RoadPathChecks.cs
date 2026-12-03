using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class RoadPathChecks
{
    private const float ORIGIN = 0, UNIT = 1, RUN = 12, MIDDLE = RUN / 2, BANK = 180, TOLERANCE = .001f;
    private const float FIRST_HANDLE = 1f / 3f, LAST_HANDLE = 2f / 3f;

    [TestMethod]
    public void RoadFramesGiveDistanceAndBankToTheChase()
    {
        var end = Vector3.UnitY * RUN;
        var path = new RoadPath([new(Vector3.Zero, Vector3.Zero, end * FIRST_HANDLE, ORIGIN),
            new(end, end * LAST_HANDLE, end, BANK)]);
        Assert.AreEqual(RUN, path.Length, TOLERANCE);
        _Near(Vector3.Zero, path.At(-RUN).Position);
        _Near(end, path.At(RUN + RUN).Position);
        _Near(-Vector3.UnitZ, path.At(path.Length).Up);
        var middle = path.At(MIDDLE);
        _Near(Vector3.UnitY * MIDDLE, middle.Position);
        _Near(Vector3.UnitY, middle.Forward);
        _Near(Vector3.UnitX, middle.Up);
        _Near(-Vector3.UnitZ, middle.Right);
    }

    [TestMethod]
    public void VerticalSectionsAndRepeatedKnotsHaveFiniteFrames()
    {
        var end = Vector3.UnitZ * RUN;
        var start = new RoadControlPoint(Vector3.Zero, Vector3.Zero, Vector3.Zero, ORIGIN);
        var path = new RoadPath([start, start, new(end, end, end, ORIGIN)]);
        var frame = path.At(MIDDLE);
        _Near(Vector3.UnitZ, frame.Forward);
        Assert.AreEqual(UNIT, frame.Right.Length(), TOLERANCE);
        Assert.AreEqual(ORIGIN, Vector3.Dot(frame.Up, frame.Forward), TOLERANCE);
        Assert.ThrowsExactly<ArgumentException>(() => new RoadPath([start, start]));
        Assert.ThrowsExactly<ArgumentException>(() => new RoadPath([start, start with { BankDegrees = float.NaN }]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => path.At(float.NaN));
    }

    [TestMethod]
    public void CurvedRoadReachesTheRaisedMidpointAfterHalfTheTravel()
    {
        var end = Vector3.UnitY * RUN;
        var lift = Vector3.UnitZ * RUN;
        var path = new RoadPath([new(Vector3.Zero, Vector3.Zero, lift, ORIGIN), new(end, end + lift, end, ORIGIN)]);
        var frame = path.At(path.Length / (UNIT + UNIT));
        Assert.IsTrue(path.Length > RUN);
        Assert.AreEqual(MIDDLE, frame.Position.Y, TOLERANCE);
        Assert.IsTrue(frame.Position.Z > MIDDLE);
        _Near(Vector3.UnitY, frame.Forward);
    }

    [TestMethod]
    public void BankingWrapsAcrossTheAngleSeam()
    {
        const float INVERTED = 170;
        var end = Vector3.UnitY * RUN;
        var path = new RoadPath([new(Vector3.Zero, Vector3.Zero, end * FIRST_HANDLE, INVERTED),
            new(end, end * LAST_HANDLE, end, -INVERTED)]);
        _Near(-Vector3.UnitZ, path.At(MIDDLE).Up);
    }

    private static void _Near(Vector3 expected, Vector3 actual) =>
        Assert.IsTrue(Vector3.Distance(expected, actual) <= TOLERANCE);
}
