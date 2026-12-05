using System.Buffers.Binary;
using System.Numerics;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CryCollisionChecks
{
    private const int ZERO = 0, ONE = 1, TWO = 2, THREE = 3, WORD = 4, HALF = 2, NODE_BYTES = 144, MESH_BYTES = 96, PHYSICS_BYTES = 160;
    private const int HEADER = 20, ENTRY = 20, CHUNK_HEADER = 16, FILE_OFFSET = 8, CHUNK_ID = 12, LENGTH = 16;
    private const int NODE_ID = 1, MESH_ID = 2, PHYSICS_ID = 3, NODE_MESH = 64, NODE_MATRIX = 84, DIAGONAL = 20, TRANSLATION = 132;
    private const int VERSION = 24, KIND = 92, DEFAULT_SLOT = 80, DATA = 96, FACES = 100, SLOT = 9, POSITIONS = 114, INDICES = 150, TABLE = 156;
    private const int BOX = 0, TRIANGLES = 1, SPHERE = 4, CYLINDER = 5, CAPSULE = 6, AXES = 3, EXTENT = 148, RADIUS = 120;
    private const uint NODE = 0xCCCC000B, MESH = 0xCCCC0000, PHYSICS = 0xCCCC0018;
    private const uint STREAM = 0xCCCC0016;
    private const int MAP = 112, FOREIGN = 119, STREAM_HEADER = 24, STREAM_COUNT = 8, STREAM_STRIDE = 12, POSITION_ID = 4, INDEX_ID = 5;
    private const int POSITION_LINK = 28, INDEX_LINK = 48, TWO_TRIANGLES = 6;
    private const float CENTIMETRES = 100f;
    private static readonly byte[] MAGIC = "CryTek"u8.ToArray();

    [TestMethod]
    [DataRow(BOX, 36, 36)]
    [DataRow(SPHERE, 144, 768)]
    [DataRow(CYLINDER, 64, 288)]
    [DataRow(CAPSULE, 160, 864)]
    public void PrimitiveNodesDecodeWithTheirWorldTransformAndSurfaceSlot(int kind, int vertices, int indices)
    {
        var physics = _Physics(kind);
        BinaryPrimitives.WriteSingleLittleEndian(physics.AsSpan(DATA), ONE);
        BinaryPrimitives.WriteSingleLittleEndian(physics.AsSpan(DATA + WORD * AXES), ONE);
        BinaryPrimitives.WriteSingleLittleEndian(physics.AsSpan(RADIUS), ONE);
        if (kind == BOX)
        {
            _LittleFloat(physics, DATA + WORD * WORD, ONE);
            _LittleFloat(physics, DATA + WORD * WORD * TWO, ONE);
            Array.ForEach(Enumerable.Range(ZERO, AXES).ToArray(), i => _LittleFloat(physics, EXTENT + i * WORD, ONE));
        }

        var shape = CryCollisionModel.Read(_Model(physics)).Single();
        Assert.HasCount(vertices, shape.Vertices);
        Assert.HasCount(indices, shape.Indices);
        Assert.AreEqual(SLOT, shape.DefaultSlot);
        Assert.IsTrue(shape.Indices.All(i => i >= ZERO && i < vertices));
    }

    [TestMethod]
    public void EmbeddedMeshPreservesWindingTranslationAndPerFaceSlot()
    {
        var physics = _Mesh();
        var shape = CryCollisionModel.Read(_Model(physics)).Single();
        CollectionAssert.AreEqual(new[] { ZERO, ONE, TWO }, shape.Indices.ToArray());
        CollectionAssert.AreEqual(new[] { Vector3.UnitX, Vector3.UnitX * TWO, Vector3.UnitX + Vector3.UnitY }, shape.Vertices.ToArray());
        Assert.AreEqual(SLOT, shape.FaceSlots!.Value.Single());
        BinaryPrimitives.WriteUInt16LittleEndian(physics.AsSpan(INDICES), THREE);
        Assert.ThrowsExactly<InvalidDataException>(() => CryCollisionModel.Read(_Model(physics)));
    }

    [TestMethod]
    public void InvalidMeshCountsFailBeforeAllocating()
    {
        var physics = _Mesh();
        BinaryPrimitives.WriteInt32LittleEndian(physics.AsSpan(DATA), int.MaxValue);
        Assert.ThrowsExactly<InvalidDataException>(() => CryCollisionModel.Read(_Model(physics)));
    }

    [TestMethod]
    public void ForeignFacesAndPointMapsSelectSharedBigEndianRenderStreams()
    {
        var physics = _Physics(TRIANGLES);
        BinaryPrimitives.WriteInt32LittleEndian(physics.AsSpan(DATA), THREE);
        BinaryPrimitives.WriteInt32LittleEndian(physics.AsSpan(FACES), ONE);
        physics[MAP] = ONE;
        BinaryPrimitives.WriteUInt16LittleEndian(physics.AsSpan(MAP + ONE), ONE);
        BinaryPrimitives.WriteUInt16LittleEndian(physics.AsSpan(MAP + ONE + HALF), TWO);
        physics[FOREIGN] = ONE;
        BinaryPrimitives.WriteUInt16LittleEndian(physics.AsSpan(FOREIGN + ONE), ONE);
        var positions = new byte[STREAM_HEADER + THREE * AXES * WORD];
        var indices = new byte[STREAM_HEADER + TWO_TRIANGLES * HALF];
        BinaryPrimitives.WriteInt32BigEndian(positions.AsSpan(STREAM_COUNT), THREE);
        BinaryPrimitives.WriteInt32BigEndian(positions.AsSpan(STREAM_STRIDE), AXES * WORD);
        BinaryPrimitives.WriteInt32BigEndian(indices.AsSpan(STREAM_COUNT), TWO_TRIANGLES);
        BinaryPrimitives.WriteInt32BigEndian(indices.AsSpan(STREAM_STRIDE), HALF);
        BinaryPrimitives.WriteUInt16BigEndian(indices.AsSpan(STREAM_HEADER + THREE * HALF), TWO);
        BinaryPrimitives.WriteUInt16BigEndian(indices.AsSpan(STREAM_HEADER + (THREE + ONE) * HALF), ONE);
        var shape = CryCollisionModel.Read(_Model(physics, (STREAM, POSITION_ID, positions), (STREAM, INDEX_ID, indices))).Single();
        CollectionAssert.AreEqual(new[] { ZERO, TWO, ONE }, shape.Indices.ToArray());
        BinaryPrimitives.WriteUInt16LittleEndian(physics.AsSpan(FOREIGN + ONE), TWO);
        Assert.ThrowsExactly<InvalidDataException>(() => CryCollisionModel.Read(_Model(physics, (STREAM, POSITION_ID, positions), (STREAM, INDEX_ID, indices))));
    }

    private static byte[] _Mesh()
    {
        var physics = _Physics(TRIANGLES);
        BinaryPrimitives.WriteInt32LittleEndian(physics.AsSpan(DATA), THREE);
        BinaryPrimitives.WriteInt32LittleEndian(physics.AsSpan(FACES), ONE);
        _LittleFloat(physics, POSITIONS + AXES * WORD, ONE);
        _LittleFloat(physics, POSITIONS + TWO * AXES * WORD + WORD, ONE);
        BinaryPrimitives.WriteUInt16LittleEndian(physics.AsSpan(INDICES + HALF), ONE);
        BinaryPrimitives.WriteUInt16LittleEndian(physics.AsSpan(INDICES + TWO * HALF), TWO);
        physics[TABLE] = ONE;
        physics[TABLE + ONE] = byte.MaxValue;
        return physics;
    }

    internal static byte[] EmbeddedModel() => _Model(_Mesh());

    private static byte[] _Physics(int kind)
    {
        var blob = new byte[PHYSICS_BYTES];
        BinaryPrimitives.WriteInt32BigEndian(blob, blob.Length - VERSION);
        BinaryPrimitives.WriteInt32LittleEndian(blob.AsSpan(VERSION), ONE);
        BinaryPrimitives.WriteInt32LittleEndian(blob.AsSpan(DEFAULT_SLOT), SLOT);
        BinaryPrimitives.WriteInt32LittleEndian(blob.AsSpan(KIND), kind);
        return blob;
    }

    private static void _LittleFloat(byte[] data, int at, float value) => BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(at), value);

    private static byte[] _Model(byte[] physics, params (uint Type, int Id, byte[] Data)[] streams)
    {
        var node = new byte[NODE_BYTES];
        var mesh = new byte[MESH_BYTES];
        BinaryPrimitives.WriteInt32BigEndian(node.AsSpan(NODE_MESH), MESH_ID);
        BinaryPrimitives.WriteInt32BigEndian(mesh.AsSpan(KIND), PHYSICS_ID);
        BinaryPrimitives.WriteInt32BigEndian(mesh.AsSpan(POSITION_LINK), POSITION_ID);
        BinaryPrimitives.WriteInt32BigEndian(mesh.AsSpan(INDEX_LINK), INDEX_ID);
        Array.ForEach(Enumerable.Range(ZERO, AXES).ToArray(), i => BinaryPrimitives.WriteSingleBigEndian(node.AsSpan(NODE_MATRIX + i * DIAGONAL), ONE));
        BinaryPrimitives.WriteSingleBigEndian(node.AsSpan(TRANSLATION), CENTIMETRES);
        (uint Type, int Id, byte[] Data)[] records = [(NODE, NODE_ID, node), (MESH, MESH_ID, mesh), (PHYSICS, PHYSICS_ID, physics), ..streams];
        return ChunkFile(records);
    }

    internal static byte[] ChunkFile((uint Type, int Id, byte[] Data)[] records)
    {
        var first = HEADER + WORD + records.Length * ENTRY;
        var data = new byte[first + records.Sum(record => CHUNK_HEADER + record.Data.Length)];
        MAGIC.CopyTo(data, ZERO);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(LENGTH), HEADER);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(HEADER), records.Length);
        var offset = first;
        Array.ForEach(Enumerable.Range(ZERO, records.Length).ToArray(), i =>
        {
            var record = records[i];
            var entry = HEADER + WORD + i * ENTRY;
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(entry), record.Type);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(entry + FILE_OFFSET), offset);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(entry + CHUNK_ID), record.Id);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(entry + LENGTH), CHUNK_HEADER + record.Data.Length);
            record.Data.CopyTo(data, offset + CHUNK_HEADER);
            offset += CHUNK_HEADER + record.Data.Length;
        });
        return data;
    }
}
