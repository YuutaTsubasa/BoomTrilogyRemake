using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class PlanarTerrainChecks
{
    [TestMethod]
    [DataRow(ORIGIN, false)]
    [DataRow(SNAP, true)]
    public void FallingFromJustBelowTheFloorUsesTheConfiguredUpperTolerance(float tolerance, bool lands)
    {
        var terrain = new PlanarTerrain([_Horizontal(GAP, Vector2.UnitY)]);
        var result = terrain.Move(Vector2.Zero, new(ORIGIN, -GAP), new(RADIUS, BODY_HEIGHT, SNAP, WALKABLE, tolerance), grounded: false);
        Assert.AreEqual(lands, result.Grounded);
        Assert.AreEqual(lands ? GAP : -GAP, result.Feet.Y);
    }

    private const float LEFT = -4f, RIGHT = 4f, BELOW = -4f, ABOVE = 4f;
    private const float ORIGIN = 0f, LOW = 1f, HIGH = 2f, ROOF = 3f;
    private const float RADIUS = .25f, BODY_HEIGHT = 1f, SNAP = .25f, WALKABLE = .5f, GAP = .125f;
    private static readonly PlanarBody BODY = new(RADIUS, BODY_HEIGHT, SNAP, WALKABLE);

    [TestMethod]
    public void AWallCanTouchTheBodyAboveItsFeetLayer()
    {
        const float SEAM = .5f, WALL_BOTTOM = .6f, WALL = .08f, PROPOSED = .1f, RADIUS_OVERRIDE = .01f, STOP = .07f, CONTACT_TOLERANCE = .00001f;
        var edge = new PlanarTerrainEdge(new(WALL, WALL_BOTTOM), new(WALL, HIGH), -Vector2.UnitX);
        var terrain = new PlanarTerrain([], [
            new(new(LEFT, ORIGIN), new(RIGHT, SEAM), ORIGIN, ORIGIN, [_Horizontal(ORIGIN, Vector2.UnitY)]),
            new(new(LEFT, SEAM), new(RIGHT, ROOF), ORIGIN, ORIGIN, [edge])
        ], ORIGIN);

        var result = terrain.Move(Vector2.Zero, new(PROPOSED, -GAP), new(RADIUS_OVERRIDE, BODY_HEIGHT, SNAP, WALKABLE), grounded: true);

        Assert.AreEqual(STOP, result.Feet.X, CONTACT_TOLERANCE);
        Assert.IsTrue(result.HitWall);
        Assert.IsTrue(result.Grounded);
    }

    [TestMethod]
    public void FallingAcrossAVerticalLayerBoundaryStillFindsTheLowerFloor()
    {
        const float SEAM = .005f, SPAWN = .01f;
        var terrain = new PlanarTerrain([], [
            new(new(LEFT, SEAM), new(RIGHT, ROOF), ORIGIN, ORIGIN, [_Horizontal(ROOF, -Vector2.UnitY)]),
            new(new(LEFT, BELOW), new(RIGHT, SEAM), ORIGIN, ORIGIN, [_Horizontal(ORIGIN, Vector2.UnitY)])
        ], ORIGIN);

        var result = terrain.Move(new(ORIGIN, SPAWN), new(ORIGIN, -GAP), new(RADIUS, BODY_HEIGHT, SNAP, WALKABLE), grounded: false);

        Assert.AreEqual(Vector2.Zero, result.Feet);
        Assert.IsTrue(result.Grounded);
    }

    [TestMethod]
    [DataRow(false, .08f, .1f)]
    [DataRow(true, .08f, .07f)]
    [DataRow(true, .05f, .04f)]
    public void ALayerBoundaryKeepsGroundSupportAndNextLayerWalls(bool wall, float wallX, float expectedX)
    {
        const float SEAM = .05f, PROPOSED = .1f, RADIUS_OVERRIDE = .01f, CONTACT_TOLERANCE = .00001f;
        var lower = new PlanarTerrainEdge(new(LEFT, ORIGIN), new(SEAM, ORIGIN), Vector2.UnitY);
        var upper = new PlanarTerrainEdge(new(SEAM, ORIGIN), new(RIGHT, ORIGIN), Vector2.UnitY);
        var barrier = new PlanarTerrainEdge(new(wallX, ORIGIN), new(wallX, HIGH), -Vector2.UnitX);
        var terrain = new PlanarTerrain([], [
            new(new(LEFT, ORIGIN), new(SEAM, ROOF), ORIGIN, ORIGIN, [lower]),
            new(new(SEAM, ORIGIN), new(RIGHT, ROOF), ORIGIN, ORIGIN, wall ? [upper, barrier] : [upper]),
            new(new(SEAM, ORIGIN), new(RIGHT, ROOF), HIGH, HIGH, [upper, barrier])
        ], ORIGIN);

        var result = terrain.Move(Vector2.Zero, new(PROPOSED, -GAP), new(RADIUS_OVERRIDE, BODY_HEIGHT, SNAP, WALKABLE), grounded: true);

        Assert.AreEqual(expectedX, result.Feet.X, CONTACT_TOLERANCE);
        Assert.AreEqual(ORIGIN, result.Feet.Y);
        Assert.IsTrue(result.Grounded);
        Assert.AreEqual(wall, result.HitWall);
    }

    [TestMethod]
    [DataRow(0f, 0f)]
    [DataRow(5f, 1f)]
    public void OverlappingLayersUseTheClosestDepth(float depth, float expectedHeight)
    {
        const float NEAR = 0f, FAR = 5f, LOWER = 0f, UPPER = 1f, TOP = 3f;
        var min = new Vector2(-GAP, -GAP);
        var max = new Vector2(GAP, TOP);
        var terrain = new PlanarTerrain([], [
            new(min, max, NEAR, NEAR, [_Horizontal(LOWER, Vector2.UnitY)]),
            new(min, max, FAR, FAR, [_Horizontal(UPPER, Vector2.UnitY)])
        ], depth);

        var hit = terrain.Move(new(ORIGIN, TOP), new(ORIGIN, LOWER), new(RADIUS, BODY_HEIGHT, SNAP, WALKABLE), grounded: false);

        Assert.IsTrue(hit.Grounded);
        Assert.AreEqual(expectedHeight, hit.Feet.Y);
    }

    [TestMethod]
    public void LandingStopsAtTheHighestCrossedFloor()
    {
        var terrain = new PlanarTerrain([_Horizontal(LOW, Vector2.UnitY), _Horizontal(HIGH, Vector2.UnitY)]);
        var hit = terrain.Move(new(ORIGIN, ABOVE), new(ORIGIN, BELOW), BODY, grounded: false);
        Assert.AreEqual(new PlanarTerrainContact(new(ORIGIN, HIGH), true, false, false), hit);
    }

    [TestMethod]
    public void AShortWallStillStopsTheLowerPartOfTheBody()
    {
        var terrain = new PlanarTerrain([new(new(ORIGIN, ORIGIN), new(ORIGIN, GAP), -Vector2.UnitX)]);
        var hit = terrain.Move(new(LEFT, ORIGIN), new(RIGHT, ORIGIN), BODY, grounded: false);
        Assert.AreEqual(new PlanarTerrainContact(new(-RADIUS, ORIGIN), false, true, false), hit);
    }

    [TestMethod]
    public void TangentWallEndsDoNotBlockWalkingOnFlatGround()
    {
        var terrain = new PlanarTerrain([
            _Horizontal(ORIGIN, Vector2.UnitY),
            new(new(ORIGIN, BELOW), Vector2.Zero, -Vector2.UnitX),
            new(new(ORIGIN, BODY_HEIGHT), new(ORIGIN, ABOVE), -Vector2.UnitX)]);
        var proposed = new Vector2(RIGHT, ORIGIN);
        var hit = terrain.Move(new(LEFT, ORIGIN), proposed, BODY, grounded: true);
        Assert.AreEqual(new PlanarTerrainContact(proposed, true, false, false), hit);
    }

    [TestMethod]
    public void AShortGapSnapsToSlopedGroundOnlyWhileGrounded()
    {
        var terrain = new PlanarTerrain([new(new(LEFT, BELOW), new(RIGHT, ABOVE), Vector2.Normalize(new(-LOW, LOW)))]);
        var previous = new Vector2(ORIGIN, ORIGIN);
        var proposed = new Vector2(-GAP, ORIGIN);
        var attached = terrain.Move(previous, proposed, BODY, grounded: true);
        var falling = terrain.Move(previous, proposed, BODY, grounded: false);
        Assert.AreEqual(new PlanarTerrainContact(new(-GAP, -GAP), true, false, false), attached);
        Assert.AreEqual(new PlanarTerrainContact(proposed, false, false, false), falling);
    }

    [TestMethod]
    public void RisingStopsTheHeadAtTheLowestCrossedCeiling()
    {
        var terrain = new PlanarTerrain([_Horizontal(ROOF, -Vector2.UnitY), _Horizontal(HIGH, -Vector2.UnitY)]);
        var hit = terrain.Move(Vector2.Zero, new(ORIGIN, ABOVE), BODY, grounded: false);
        Assert.AreEqual(new PlanarTerrainContact(new(ORIGIN, HIGH - BODY_HEIGHT), false, false, true), hit);
    }

    [TestMethod]
    public void WallsStopTheBodyAtItsRadiusFromEitherSide()
    {
        var terrain = new PlanarTerrain([
            new(new(ORIGIN, BELOW), new(ORIGIN, ABOVE), Vector2.UnitX),
            new(new(ORIGIN, ABOVE), new(ORIGIN, BELOW), -Vector2.UnitX)]);
        var fromLeft = terrain.Move(new(LEFT, ORIGIN), new(RIGHT, ORIGIN), BODY, grounded: false);
        var fromRight = terrain.Move(new(RIGHT, ORIGIN), new(LEFT, ORIGIN), BODY, grounded: false);
        Assert.AreEqual(new PlanarTerrainContact(new(-RADIUS, ORIGIN), false, true, false), fromLeft);
        Assert.AreEqual(new PlanarTerrainContact(new(RADIUS, ORIGIN), false, true, false), fromRight);
    }

    private static PlanarTerrainEdge _Horizontal(float y, Vector2 normal) => new(new(LEFT, y), new(RIGHT, y), normal);
}
