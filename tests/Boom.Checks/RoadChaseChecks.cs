using System.Numerics;
using System.Text.Json;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class RoadChaseChecks
{
    private const string ROAD = "synthetic chase", OTHER = "other road";
    private const float REST = 0, RIGHT = 1, WIDTH = 2, RUN = 128, STEER_SPEED = 10, SPEED = 32;
    private const float BANK = 90, TOLERANCE = .0001f;
    private const int FIRST = 0, FULL_RUN_SECONDS = 5;

    [TestMethod]
    public void FreshInputSteersAndJumpsRelativeToTheBankedSurface()
    {
        var chase = new RoadChase(_Road());
        var initial = chase.State;
        ChaseRide? published = null;
        chase.Changed += state => published = state;
        chase.Step(new(RIGHT, true));
        Assert.AreEqual(chase.State, published);
        Assert.AreEqual(REST, initial.Distance);
        Assert.AreEqual(SPEED / RoadChase.HERTZ, chase.State.Distance, TOLERANCE);
        Assert.AreEqual(STEER_SPEED / RoadChase.HERTZ, chase.State.Lane, TOLERANCE);
        Assert.IsTrue(chase.State.Lift > REST);
        Assert.IsTrue(chase.State.LiftSpeed > REST);
        var expected = new Vector3(chase.State.Lift, chase.State.Distance, -chase.State.Lane);
        Assert.IsTrue(Vector3.Distance(expected, chase.Feet) < TOLERANCE);
        var held = chase.Advance(chase.State, new(RIGHT, true));
        var released = chase.Advance(chase.State, new(RIGHT, false));
        Assert.AreEqual(released, held);
    }

    [TestMethod]
    public void MidairSaveReplaysAtTheSamePositionAndStopsAtTheEndpoint()
    {
        var road = _Road();
        var chase = new RoadChase(road);
        chase.Step(new(RIGHT, true));
        var saved = JsonSerializer.Deserialize<ChaseRide>(JsonSerializer.Serialize(chase.State));
        var restored = new RoadChase(road, saved);
        var held = new ChaseInput(RIGHT, false);
        Array.ForEach(Enumerable.Range(FIRST, RoadChase.HERTZ).ToArray(), _ =>
        {
            chase.Step(held);
            restored.Step(held);
            Assert.AreEqual(chase.State, restored.State);
            Assert.AreEqual(chase.Feet, restored.Feet);
        });
        Assert.AreEqual(WIDTH, chase.State.Lane);
        Assert.AreEqual(REST, chase.State.Lift);
        Assert.AreEqual(REST, chase.State.LiftSpeed);
        Array.ForEach(Enumerable.Range(FIRST, FULL_RUN_SECONDS * RoadChase.HERTZ).ToArray(), _ => chase.Step(held));
        Assert.IsTrue(chase.Finished);
        var end = chase.State;
        Assert.AreEqual(road.Path.Length, end.Distance);
        chase.Step(new(-RIGHT, true));
        Assert.AreEqual(end, chase.State);
    }

    [TestMethod]
    public void InvalidSavedRoadOrInputCannotChangeTheRunningState()
    {
        var road = _Road();
        var chase = new RoadChase(road);
        var start = chase.State;
        Assert.ThrowsExactly<ArgumentException>(() => new RoadChase(road, start with { Road = OTHER }));
        Assert.ThrowsExactly<ArgumentException>(() => new RoadChase(road, start with { Distance = RUN + RUN }));
        Assert.ThrowsExactly<ArgumentException>(() => new RoadChase(road, start with { Lane = WIDTH + WIDTH }));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => chase.Step(new(float.NaN, false)));
        Assert.AreEqual(start, chase.State);
    }

    private static RoadDefinition _Road()
    {
        var end = Vector3.UnitY * RUN;
        return new(ROAD, WIDTH, [new(Vector3.Zero, Vector3.Zero, Vector3.Zero, BANK), new(end, end, end, BANK)]);
    }
}
