using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseOpeningChecks
{
    private const string MOVIE = "opening-film", MUSIC = "opening-cue", ROAD = "opening-road", OTHER = "other";
    private const float ORIGIN = 0, START = 12, END = 24, WIDTH = 2, TOLERANCE = .35f;
    private const float FIRST_HANDLE = 1f / 3f, LAST_HANDLE = 2f / 3f;

    [TestMethod]
    public void MovieDestinationSelectsTheStartingDistanceForTheFirstInput()
    {
        var road = _Road(ROAD);
        var opening = new ChaseOpening(MOVIE, MUSIC, ROAD, Vector3.UnitY * START + Vector3.UnitZ);
        using var cooked = new MemoryStream();
        opening.Write(cooked);
        cooked.Position = (long)ORIGIN;
        var read = ChaseOpening.Read(cooked);
        Assert.AreEqual(MOVIE, read.Movie);
        Assert.AreEqual(MUSIC, read.Music);
        Assert.AreEqual(opening.Destination, read.Destination);
        var chase = read.BeginChase(road);
        var first = chase.State.Distance;
        Assert.AreEqual(START, first, TOLERANCE);
        Assert.AreEqual(ORIGIN, chase.Feet.Z);
        chase.Step(default);
        Assert.IsGreaterThan(first, chase.State.Distance);
    }

    [TestMethod]
    public void FreshGameRejectsMismatchedRoadOrUnreachableDestination()
    {
        var road = _Road(ROAD);
        Assert.ThrowsExactly<InvalidDataException>(() => new ChaseOpening(MOVIE, null, OTHER, Vector3.Zero).BeginChase(road));
        Assert.ThrowsExactly<InvalidDataException>(() => new ChaseOpening(MOVIE, null, ROAD, Vector3.UnitZ * END).BeginChase(road));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => road.Path.NearestDistance(Vector3.UnitY * float.NaN));
    }

    private static RoadDefinition _Road(string name)
    {
        var end = Vector3.UnitY * END;
        return new(name, WIDTH, [new(Vector3.Zero, Vector3.Zero, end * FIRST_HANDLE, ORIGIN), new(end, end * LAST_HANDLE, end, ORIGIN)]);
    }
}
