using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class PlanarMotionChecks
{
    private const float ZERO = 0f, FULL = 1f, HALF = .5f, EDGE = 4f, WALL = .1f;
    private const float SPEED = 6f, ACCELERATION = 60f, GRAVITY = 60f, TERMINAL = 8f, JUMP = 12f;
    private const float RADIUS = .025f, SNAP = .05f, STEP = 1f / FixedStepClock.STEPS_PER_SECOND;
    private const int ZERO_INT = 0, AIRTIME = 40;
    private static readonly PlanarBody BODY = new(RADIUS, FULL, SNAP, HALF);
    private static readonly PlanarMotionTuning TUNING = new(SPEED, ACCELERATION, GRAVITY, TERMINAL, JUMP);
    private static readonly PlanarTerrainEdge FLOOR = new(new(-EDGE, ZERO), new(EDGE, ZERO), Vector2.UnitY);
    private static readonly PlanarMotion START = new(Vector2.Zero, Vector2.Zero, true);

    [TestMethod]
    public void AJumpPressLaunchesThenLandsWithoutAnotherPress()
    {
        var terrain = new PlanarTerrain([FLOOR]);
        var jump = new PlanarMotionInput(ZERO, true);
        var airborne = START.Step(jump, TUNING, terrain, BODY);
        Assert.IsFalse(airborne.Grounded);
        Assert.IsGreaterThan(ZERO, airborne.Feet.Y);

        var landing = Enumerable.Range(ZERO_INT, AIRTIME).Aggregate(airborne, (state, _) => state.Step(default, TUNING, terrain, BODY));
        Assert.IsTrue(landing.Grounded);
        Assert.AreEqual(Vector2.Zero, landing.Feet);
        Assert.AreEqual(Vector2.Zero, landing.Velocity);
        Assert.IsFalse(landing.Step(jump, TUNING, terrain, BODY).Grounded);
    }

    [TestMethod]
    public void HorizontalMotionAcceleratesAndStopsAtAContact()
    {
        var edge = new PlanarTerrainEdge(new(WALL, ZERO), new(WALL, EDGE), -Vector2.UnitX);
        var terrain = new PlanarTerrain([FLOOR, edge]);
        var move = new PlanarMotionInput(FULL, false);
        var first = START.Step(move, TUNING, terrain, BODY);
        Assert.AreEqual(ACCELERATION * STEP, first.Velocity.X);
        Assert.AreEqual(new Vector2(ACCELERATION * STEP * STEP, ZERO), first.Feet);

        var hit = Enumerable.Range(ZERO_INT, AIRTIME).Aggregate(first, (state, _) => state.Step(move, TUNING, terrain, BODY));
        Assert.AreEqual(new Vector2(WALL - RADIUS, ZERO), hit.Feet);
        Assert.AreEqual(Vector2.Zero, hit.Velocity);
        Assert.IsTrue(hit.Grounded);
    }

    [TestMethod]
    public void ImpactEndsARiseAndFallingRespectsTerminalSpeed()
    {
        var roofY = BODY.Height + SNAP;
        var roof = new PlanarTerrainEdge(new(-EDGE, roofY), new(EDGE, roofY), -Vector2.UnitY);
        var headHit = START.Step(new(ZERO, true), TUNING, new([roof]), BODY);
        Assert.AreEqual(new Vector2(ZERO, roofY - BODY.Height), headHit.Feet);
        Assert.AreEqual(ZERO, headHit.Velocity.Y);

        var falling = new PlanarMotion(Vector2.Zero, new(ZERO, -TERMINAL), false);
        var next = falling.Step(default, TUNING, new([]), BODY);
        Assert.AreEqual(-TERMINAL, next.Velocity.Y);
    }

    [TestMethod]
    public void GlideChangesFallingGravityWhileLeavingAscentIntact()
    {
        const float RISING = 5f, FALLING = -1f, NEXT_FALL_SPEED = -1.5f, GLIDE_LIMIT = 2f;
        var glide = new PlanarGlide(HALF, GLIDE_LIMIT);
        var held = new PlanarMotionInput(ZERO, false, AbilityHeld: true);
        var rising = new PlanarMotion(Vector2.UnitY, new(ZERO, RISING), false);
        var flying = rising with { Velocity = new(ZERO, FALLING) };
        var terrain = new PlanarTerrain([]);

        Assert.AreEqual(rising.Step(default, TUNING, terrain, BODY), rising.Step(held, TUNING, terrain, BODY, glide));
        Assert.AreEqual(NEXT_FALL_SPEED, flying.Step(held, TUNING, terrain, BODY, glide).Velocity.Y);
    }

    [TestMethod]
    public void HeldGlideSlowsTheFirstStepOffAnEdge()
    {
        const float GRAVITY_SCALE = .1f, GLIDE_LIMIT = .25f;
        var glide = new PlanarGlide(GRAVITY_SCALE, GLIDE_LIMIT);
        var edge = FLOOR with { End = Vector2.Zero };
        var terrain = new PlanarTerrain([edge]);
        var held = new PlanarMotionInput(FULL, false, AbilityHeld: true);

        Assert.AreEqual(START, START.Step(held with { Horizontal = ZERO }, TUNING, terrain, BODY, glide));
        var offEdge = START.Step(held, TUNING, terrain, BODY, glide);
        Assert.IsFalse(offEdge.Grounded);
        Assert.AreEqual(-GRAVITY * STEP * GRAVITY_SCALE, offEdge.Velocity.Y);
    }
}
