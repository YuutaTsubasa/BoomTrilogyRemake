using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldHazardBoundsChecks
{
    private const float EXTENT = 1f, HALF_WIDTH = .4f, GAP = .01f, FAR = 8f, LONG = 4f, HALF = .5f;
    private const float QUARTER_TURN = MathF.PI / 2f;
    private static readonly HandheldObstacleBounds CUBE = new(-Vector3.One, Vector3.One);

    [TestMethod]
    public void FootprintHitsAnInclusiveWallAndCrossesAWaterBoxBetweenFrames()
    {
        var hazard = new HandheldHazardBounds(CUBE, Matrix4x4.Identity);
        var wall = Vector3.UnitX * (EXTENT + HALF_WIDTH);
        var outside = wall + Vector3.UnitX * GAP;
        Assert.IsTrue(hazard.Touches(wall, wall));
        Assert.IsFalse(hazard.Touches(outside, outside));
        Assert.IsTrue(hazard.Touches(-Vector3.UnitX * FAR, Vector3.UnitX * FAR));
        Assert.IsFalse(hazard.Touches(-Vector3.UnitX * FAR + Vector3.UnitZ * FAR, Vector3.UnitX * FAR + Vector3.UnitZ * FAR));
        Assert.IsTrue(hazard.Touches(Vector3.UnitY * EXTENT, Vector3.UnitY * EXTENT));
    }

    [TestMethod]
    public void ShortMovementCanEnterThroughEitherFace()
    {
        const float SHORT_STEP = .000002f;
        var hazard = new HandheldHazardBounds(CUBE, Matrix4x4.Identity);
        var inner = Vector3.UnitX * (EXTENT + HALF_WIDTH - SHORT_STEP);
        var outer = Vector3.UnitX * (EXTENT + HALF_WIDTH + SHORT_STEP);
        Assert.IsFalse(hazard.Touches(outer, outer));
        Assert.IsTrue(hazard.Touches(outer, inner));
        Assert.IsTrue(hazard.Touches(-outer, -inner));
    }

    [TestMethod]
    public void TransformedNarrowVolumeFollowsItsAuthoredOrientationAndScale()
    {
        var local = new HandheldObstacleBounds(new(-LONG, -EXTENT, -EXTENT), new(LONG, EXTENT, EXTENT));
        var origin = new Vector3(FAR, EXTENT, -FAR);
        var pose = Matrix4x4.CreateScale(EXTENT, EXTENT, HALF) * Matrix4x4.CreateRotationY(QUARTER_TURN) * Matrix4x4.CreateTranslation(origin);
        Assert.IsTrue(Matrix4x4.Invert(pose, out var inverse));
        var hazard = new HandheldHazardBounds(local, inverse);
        var end = origin + Vector3.UnitZ * LONG;
        Assert.IsTrue(hazard.Touches(end, end));
        Assert.IsFalse(hazard.Touches(origin + Vector3.UnitX * LONG, origin + Vector3.UnitX * LONG));
    }

    [TestMethod]
    public void ParentMotionCanCrossAStationaryPlayerUsingEitherSourceRepresentation()
    {
        var hazard = new HandheldHazardBounds(CUBE, Matrix4x4.Identity);
        var left = -Vector3.UnitX * FAR;
        var right = Vector3.UnitX * FAR;
        Assert.IsFalse(hazard.Touches(Vector3.Zero, Vector3.Zero, left, left));
        Assert.IsTrue(hazard.Touches(Vector3.Zero, Vector3.Zero, left, right));
        Assert.IsTrue(hazard.Touches(Vector3.Zero, Vector3.Zero, Matrix4x4.CreateTranslation(left), Matrix4x4.CreateTranslation(right)));
        Assert.ThrowsExactly<InvalidDataException>(() => hazard.Touches(Vector3.Zero, Vector3.Zero, Matrix4x4.CreateScale(Vector3.Zero), Matrix4x4.Identity));
    }

    [TestMethod]
    public void RotatingAThinArmBringsItsLongAxisIntoThePlayersLane()
    {
        const float THIN = .15f, REACH = 3f;
        var arm = new HandheldHazardBounds(new(new(-LONG, -HALF, -THIN), new(LONG, HALF, THIN)), Matrix4x4.Identity);
        var player = Vector3.UnitZ * REACH;
        Assert.IsFalse(arm.Touches(player, player, Matrix4x4.Identity, Matrix4x4.Identity));
        Assert.IsTrue(arm.Touches(player, player, Matrix4x4.Identity, Matrix4x4.CreateRotationY(QUARTER_TURN)));
    }
}
