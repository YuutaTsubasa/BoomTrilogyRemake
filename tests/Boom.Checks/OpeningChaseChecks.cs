using System.Numerics;
using System.Text;
using Boom.Remake.Engine.Lyric;
using Boom.Remake.Replays;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class OpeningChaseChecks
{
    private const string FIRST = "first", SECOND = "second", MOVIE = "movie";
    private const float REST = 0, UNIT = 1, LENGTH = 24, END = 48, PAD_AT = 4, SPEED = 20, SECONDS = .25f;
    private const int START = 0;
    private const string START_FLIGHT = """[{"ticks":10,"side":0,"jump":false}]""";
    private const string FINISH = """[{"ticks":90,"side":0,"jump":true}]""";

    [TestMethod]
    public void MidflightSaveFinishesOnTheSameRoadAndWorldPosition()
    {
        var course = _Course();
        var ticks = START;
        course.Changed += _ => ticks++;
        _Run(course, START_FLIGHT);
        Assert.IsTrue(course.State is ChaseSegment.Flying);
        using var save = new MemoryStream();
        course.State.Write(save);
        save.Position = START;
        var restored = _Course(ChaseSegment.Read(save));
        Assert.AreEqual(course.Feet, restored.Feet);
        _Run(course, FINISH);
        _Run(restored, FINISH);
        const int TOTAL_TICKS = 100;
        Assert.AreEqual(TOTAL_TICKS, ticks);
        Assert.AreEqual(course.State, restored.State);
        Assert.AreEqual(course.Feet, restored.Feet);
        Assert.IsTrue(course.State is ChaseSegment.Riding { Ride.Road: SECOND });
        Assert.IsTrue(course.AtRoadEnd);
    }

    [TestMethod]
    public void InvalidInputRunAndMismatchedFlightFailBeforeAdvancing()
    {
        var course = _Course();
        var initial = course.State;
        const string INVALID = """[{"ticks":10,"side":0,"jump":false},{"ticks":0,"side":0,"jump":false}]""";
        Assert.ThrowsExactly<InvalidDataException>(() => _Run(course, INVALID));
        Assert.AreSame(initial.Value, course.State.Value);
        Assert.ThrowsExactly<InvalidDataException>(() => _Course(new ChaseSegment.Flying(Vector3.Zero, START)));
        Assert.ThrowsExactly<InvalidDataException>(() => _Course(new ChaseSegment.Riding(default)));
        ChaseSegment missing = default;
        Assert.ThrowsExactly<ArgumentException>(() => _Course(missing));
        Assert.ThrowsExactly<ArgumentException>(() => course.Advance(missing, new(REST, false)));
    }

    private static void _Run(OpeningChase course, string inputs)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(inputs));
        ChaseReplay.Run(course, stream);
    }

    private static OpeningChase _Course(ChaseSegment? saved = null)
    {
        var first = _Road(FIRST, REST, LENGTH);
        var second = _Road(SECOND, LENGTH, END);
        var opening = new ChaseOpening(MOVIE, null, FIRST, Vector3.Zero);
        var pad = new ChaseLaunchPad(Vector3.UnitY * PAD_AT, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ,
            -Vector3.One, Vector3.One, Vector3.UnitY * LENGTH, SPEED, SECONDS);
        return new(opening, first, pad, second, saved);
    }

    private static RoadDefinition _Road(string name, float from, float to)
    {
        var start = Vector3.UnitY * from;
        var end = Vector3.UnitY * to;
        return new(name, UNIT, [new(start, start, start, REST), new(end, end, end, REST)]);
    }
}
