using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ArenaTerrainChecks
{
    private const int ORIGIN = 0, POINT = 1, WIDTH = 4, OUTSIDE = 5, FACE_COUNT = 18;
    private const float HALF = .5f, RADIUS = .34f, OFFSET = .25f, EPSILON = .000001f;

    [TestMethod]
    public void CookedTerrainReturnsTheNearestOrientedFloorAndCeiling()
    {
        var a = Vector3.Zero;
        var b = new Vector3(WIDTH, ORIGIN, WIDTH);
        var c = new Vector3(ORIGIN, WIDTH, ORIGIN);
        var incline = new ArenaTriangle(a, b, c);
        var ceiling = new ArenaTriangle(c + Vector3.UnitZ, b + Vector3.UnitZ, a + Vector3.UnitZ);
        var extra = Enumerable.Range(POINT, FACE_COUNT).Select(index =>
        {
            var offset = Vector3.UnitX * index * WIDTH;
            return new ArenaTriangle(a + offset, b + offset, c + offset);
        });
        var terrain = new ArenaTerrain([incline, ceiling, ..extra], []);
        using var data = new MemoryStream();
        terrain.Write(data);
        data.Position = ORIGIN;
        var copy = ArenaTerrain.Read(data);
        var sample = new Vector3(HALF, HALF, ORIGIN);
        Assert.AreEqual(HALF, copy.Height(sample, ORIGIN, WIDTH)!.Value, EPSILON);
        Assert.AreEqual(HALF + POINT, copy.Ceiling(sample, ORIGIN, WIDTH)!.Value, EPSILON);
        Assert.IsNull(copy.Height(sample, POINT, WIDTH));
        Assert.IsNull(copy.Height(-Vector3.One, ORIGIN, WIDTH));
    }

    [TestMethod]
    public void BlockingFaceSlidesTheBodyAlongTheWallAndKeepsItsTangentialMotion()
    {
        var wall = new ArenaTriangle(Vector3.Zero, Vector3.UnitY * WIDTH, Vector3.UnitZ * WIDTH);
        var terrain = new ArenaTerrain([wall], []);
        var start = new Vector3(HALF, HALF, ORIGIN);
        var goal = new Vector3(-OFFSET, POINT, ORIGIN);
        var result = terrain.Slide(start, goal);
        Assert.AreEqual(RADIUS, result.X, EPSILON);
        Assert.AreEqual(goal.Y, result.Y);
        Assert.AreEqual(start, terrain.Slide(goal, start));
    }

    [TestMethod]
    public void LeashKeepsInteriorPointsAndClampsOutsideTargetsToTheNearestEdge()
    {
        var leash = new ArenaLeash(POINT, [Vector3.Zero, Vector3.UnitX * WIDTH, new(WIDTH, WIDTH, ORIGIN), Vector3.UnitY * WIDTH]);
        var terrain = new ArenaTerrain([new(Vector3.Zero, Vector3.UnitX, Vector3.UnitY)], [leash]);
        var id = new ArenaEnemyId(ORIGIN, POINT, ORIGIN);
        Assert.AreEqual(Vector2.One, terrain.ChaseGoal(id, Vector2.One));
        Assert.AreEqual(new Vector2(WIDTH, POINT), terrain.ChaseGoal(id, new(OUTSIDE, POINT)));
        Assert.AreEqual(new Vector2(OUTSIDE, POINT), terrain.ChaseGoal(id with { Point = OUTSIDE }, new(OUTSIDE, POINT)));
        Assert.ThrowsExactly<InvalidDataException>(() => new ArenaTerrain(terrain.Faces, [leash, leash]));
        Assert.ThrowsExactly<InvalidDataException>(() => new ArenaTriangle(Vector3.One, Vector3.One, Vector3.Zero));
    }
}
