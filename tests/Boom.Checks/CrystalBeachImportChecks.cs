using System.Buffers.Binary;
using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Handheld;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CrystalBeachImportChecks
{
    private const int VERSION = 2, COUNT = 1, SECTION = 7, EDGE = 40, EDGE_SIZE = 72, START = 0, END = EDGE + EDGE_SIZE;
    private const int LAYERS = 4, KIND = 8, EDGES = 12, MIN_Z = 24, MAX_Z = 36, FINISH_X = EDGE + 12, NORMAL_Y = EDGE + 40;
    private const float FAR_Z = 8f, NEAR_Z = -2f, X = 3f, UP = 1f;
    private const string ID = "Id", NAME = "Beach01", LEVEL = "Level";
    private const uint TIME = 3747484206, RINGS = 1504644722;

    [TestMethod]
    public void LinkedSpringsUseTheSourceImpulseAndTerminalForward()
    {
        const string FLOOR_MODEL = "STATIC_SpringFloorA", WALL_MODEL = "STATIC_SpringWallA", ROLLER_MODEL = "STATIC_SpeedRoller";
        const string FLOOR = "floor", WALL = "wall", ROLLER = "roller";
        const float HALF_TURN_DIVISOR = 2f, ENTRY_SPEED = 30f, WALL_SPEED = 42f, ROLLER_SPEED = 25f;
        var floor = new CrystalFloorSpringPrefab(HandheldNameHash.Compute(FLOOR_MODEL), Vector3.Zero, UP);
        CrystalSpringPlacement Board(string name, uint definition, float impulse, string? target, Matrix4x4 transform) =>
            new(new(name, definition, definition, true, transform), impulse, target);
        var entry = Board(FLOOR, floor.Definition, ENTRY_SPEED, WALL, Matrix4x4.CreateRotationX(-MathF.PI / HALF_TURN_DIVISOR));
        var wall = Board(WALL, HandheldNameHash.Compute(WALL_MODEL), WALL_SPEED, ROLLER, Matrix4x4.CreateTranslation(X, UP, FAR_Z));
        var roller = Board(ROLLER, HandheldNameHash.Compute(ROLLER_MODEL), ROLLER_SPEED, null, Matrix4x4.CreateRotationY(MathF.PI / HALF_TURN_DIVISOR));
        var path = CrystalSpringPlacement.FloorSprings([roller, entry, wall], floor).Single().Path!.Value;
        CollectionAssert.AreEqual(new PlanarSpringLeg[] { new(new(X, UP), FAR_Z, ENTRY_SPEED), new(Vector2.Zero, START, WALL_SPEED) }, path.Legs.ToArray());
        Assert.AreEqual(ROLLER_SPEED, path.ExitVelocity.X);
        Assert.ThrowsExactly<InvalidDataException>(() => CrystalSpringPlacement.FloorSprings([entry, wall], floor));
        Assert.ThrowsExactly<InvalidDataException>(() => CrystalSpringPlacement.FloorSprings([entry, wall with { Target = FLOOR }], floor));
    }

    [TestMethod]
    public void ReadsOnlyTheCollisionEntryAndPreservesLayerDepthAndNormals()
    {
        var bytes = _Collision();
        using var data = new MemoryStream(bytes);
        var layer = HandheldCollision.Read(data, END).Single();
        Assert.AreEqual(END, data.Position);
        Assert.AreEqual(NEAR_Z, layer.MinDepth);
        Assert.AreEqual(FAR_Z, layer.MaxDepth);
        Assert.AreEqual(new PlanarTerrainEdge(Vector2.Zero, Vector2.UnitX * X, Vector2.UnitY), layer.Edges.Single());
    }

    [TestMethod]
    [DataRow(END - COUNT)]
    [DataRow(END + COUNT)]
    public void RejectsAnEdgeCrossingTheEntryOrTrailingBytes(int length)
    {
        using var data = new MemoryStream(_Collision());
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldCollision.Read(data, length));
    }

    [TestMethod]
    public void ReadsSecondsAsFloatAndRingsAsIntegerFromTheSelectedRecord()
    {
        const float SECONDS = 12f;
        const int TARGET = 45;
        var row = new HandheldScriptNode(HandheldNameHash.Compute(LEVEL), [new(HandheldNameHash.Compute(ID), [], NAME),
            new(TIME, [.. BitConverter.GetBytes(SECONDS)], null), new(RINGS, [.. BitConverter.GetBytes(TARGET)], null)], []);
        var goal = CrystalBeachImport.Goal([row], new Vector3(X, UP, FAR_Z));
        Assert.AreEqual(TARGET, goal.TargetRings);
        Assert.AreEqual((long)SECONDS * FixedStepClock.STEPS_PER_SECOND, goal.TargetTicks);
        Assert.AreEqual(FAR_Z, goal.TeleporterDepth);
        Assert.ThrowsExactly<InvalidDataException>(() => CrystalBeachImport.Goal([row, row], Vector3.Zero));
    }

    private static byte[] _Collision()
    {
        var bytes = new byte[END + COUNT];
        void Word(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), value);
        void Float(int at, float value) => BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at), value);
        Word(START, VERSION);
        Word(LAYERS, COUNT);
        Word(KIND, SECTION);
        Word(EDGES, COUNT);
        Float(MIN_Z, NEAR_Z);
        Float(MAX_Z, FAR_Z);
        Float(FINISH_X, X);
        Float(NORMAL_Y, UP);
        return bytes;
    }
}
