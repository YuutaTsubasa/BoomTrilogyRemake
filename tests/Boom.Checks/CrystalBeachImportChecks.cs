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
    public void ReadsOnlyTheCollisionEntryAndPreservesLayerDepthAndNormals()
    {
        var bytes = _Collision();
        using var data = new MemoryStream(bytes);
        var layer = HandheldCollision.Read(data, END).Single().ToPlanar();
        Assert.AreEqual(END, data.Position);
        Assert.AreEqual(NEAR_Z, layer.MinDepth);
        Assert.AreEqual(FAR_Z, layer.MaxDepth);
        Assert.AreEqual(new PlanarTerrainEdge(Vector2.Zero, Vector2.UnitX * X, Vector2.UnitY), layer.Edges.Single());
    }

    [TestMethod]
    public void CollisionKeepsDepthAndSignedLinksUntilPlanarProjection()
    {
        const int START_Z = EDGE + 8, END_Z = EDGE + 20, NORMAL_Z = EDGE + 44;
        const int PREVIOUS = EDGE + 60, NEXT = EDGE + 64, UNUSED = EDGE + 68, NO_LINK = -1, SENTINEL = 17;
        var bytes = _Collision();
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(START_Z), NEAR_Z);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(END_Z), FAR_Z);
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(NORMAL_Z), UP);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(PREVIOUS), NO_LINK);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(NEXT), START);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(UNUSED), SENTINEL);
        using var data = new MemoryStream(bytes);
        var layer = HandheldCollision.Read(data, END).Single();
        Assert.AreEqual(END, data.Position);
        var edge = layer.Edges.Single();
        Assert.AreEqual(new Vector3(START, START, NEAR_Z), edge.Start);
        Assert.AreEqual(new Vector3(X, START, FAR_Z), edge.End);
        Assert.AreEqual(new Vector3(START, UP, UP), edge.Normal);
        Assert.AreEqual(NO_LINK, edge.Previous);
        Assert.AreEqual(START, edge.Next);
        Assert.AreEqual(new PlanarTerrainEdge(Vector2.Zero, Vector2.UnitX * X, Vector2.UnitY), layer.ToPlanar().Edges.Single());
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
