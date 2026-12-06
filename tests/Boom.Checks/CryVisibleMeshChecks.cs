using System.Buffers.Binary;
using System.Numerics;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CryVisibleMeshChecks
{
    private const int ZERO = 0, ONE = 1, TWO = 2, THREE = 3, WORD = sizeof(int), HALF = sizeof(ushort), VECTOR = 12;
    private const int NODE_BYTES = 144, MESH_BYTES = 96, NODE_MESH = 64, MATRIX = 84, DIAGONAL = 20, ORIGIN = 132;
    private const int MESH_ID = 1, SUBSET_ID = 2, POSITION_ID = 3, INDEX_ID = 4, UV_ID = 5, NORMAL_ID = 6, NODE_ID = 7;
    private const int SUBSET_LINK = 20, POSITION_LINK = 28, INDEX_LINK = 48, UV_LINK = 36, NORMAL_LINK = 32;
    private const int HEADER = 24, COUNT = 8, STRIDE = 12, SUB_HEADER = 16, SUB_BYTES = 36, SLOT_AT = 16, SLOT = 8;
    private const float CENTIMETRES = 100f;
    private const uint NODE = 0xcccc000b, MESH = 0xcccc0000;
    private const byte HIDDEN = (byte)'$';

    [TestMethod]
    [DataRow(HALF, false)]
    [DataRow(WORD, true)]
    public void ReadsVisibleSubsetWithAuthoredOrRebuiltNormals(int width, bool normals)
    {
        var mesh = CryVisibleMesh.Read(MeshFixture(width, normals)).Single();
        Assert.AreEqual(SLOT, mesh.Slot);
        CollectionAssert.AreEqual(new[] { ZERO, ONE, TWO }, mesh.Indices);
        CollectionAssert.AreEqual(new[] { Vector3.UnitX, Vector3.UnitX + Vector3.UnitX, Vector3.UnitX + Vector3.UnitY }, mesh.Vertices);
        Assert.IsTrue(mesh.Normals.All(n => n == (normals ? Vector3.UnitY : Vector3.UnitZ)));
        Assert.AreEqual(Vector2.UnitX, mesh.Uv[ONE]);
    }

    [TestMethod]
    public void SkipsHelpersAndRejectsAnInvalidVertexReference()
    {
        var chunks = MeshFixture(WORD, false);
        var node = chunks[NODE_ID].Data.ToArray();
        node[ZERO] = HIDDEN;
        var helpers = new Dictionary<int, CryModelChunk>(chunks) { [NODE_ID] = new CryModelChunk(NODE, node, Version: ZERO) };
        Assert.IsEmpty(CryVisibleMesh.Read(helpers));
        var invalid = chunks[INDEX_ID].Data.ToArray();
        _Word(invalid, HEADER, int.MaxValue);
        chunks[INDEX_ID] = new CryModelChunk(ZERO, invalid, Version: ZERO);
        Assert.ThrowsExactly<InvalidDataException>(() => CryVisibleMesh.Read(chunks));
    }

    internal static Dictionary<int, CryModelChunk> MeshFixture(int width, bool authoredNormals)
    {
        var node = new byte[NODE_BYTES];
        var mesh = new byte[MESH_BYTES];
        var ranges = new byte[SUB_HEADER + SUB_BYTES];
        _Word(node, NODE_MESH, MESH_ID);
        Array.ForEach(Enumerable.Range(ZERO, THREE).ToArray(), i => _Float(node, MATRIX + i * DIAGONAL, ONE));
        _Float(node, ORIGIN, CENTIMETRES);
        _Word(mesh, SUBSET_LINK, SUBSET_ID); _Word(mesh, POSITION_LINK, POSITION_ID); _Word(mesh, INDEX_LINK, INDEX_ID);
        _Word(mesh, UV_LINK, UV_ID); _Word(mesh, NORMAL_LINK, authoredNormals ? NORMAL_ID : ZERO);
        _Word(ranges, WORD, ONE); _Word(ranges, SUB_HEADER + WORD, THREE); _Word(ranges, SUB_HEADER + SLOT_AT, SLOT);
        var positions = Stream(VECTOR);
        _Float(positions, HEADER + VECTOR, ONE); _Float(positions, HEADER + TWO * VECTOR + WORD, ONE);
        var uv = Stream(VECTOR);
        _Float(uv, HEADER + VECTOR, ONE);
        var elements = Stream(width);
        var normals = Stream(VECTOR);
        Array.ForEach(Enumerable.Range(ZERO, THREE).ToArray(), i =>
        {
            if (width == WORD)
                _Word(elements, HEADER + i * width, i);
            else
                BinaryPrimitives.WriteUInt16BigEndian(elements.AsSpan(HEADER + i * width), (ushort)i);
            _Float(normals, HEADER + i * VECTOR + WORD, ONE);
        });
        return new() { [NODE_ID] = new CryModelChunk(NODE, node, Version: ZERO), [MESH_ID] = new CryModelChunk(MESH, mesh, Version: ZERO), [SUBSET_ID] = new CryModelChunk(ZERO, ranges, Version: ZERO),
            [POSITION_ID] = new CryModelChunk(ZERO, positions, Version: ZERO), [INDEX_ID] = new CryModelChunk(ZERO, elements, Version: ZERO), [NORMAL_ID] = new CryModelChunk(ZERO, normals, Version: ZERO), [UV_ID] = new CryModelChunk(ZERO, uv, Version: ZERO) };

        static byte[] Stream(int stride)
        {
            var data = new byte[HEADER + THREE * stride];
            _Word(data, COUNT, THREE); _Word(data, STRIDE, stride);
            return data;
        }
    }

    private static void _Word(byte[] bytes, int at, int value) => BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(at), value);
    private static void _Float(byte[] bytes, int at, float value) => BinaryPrimitives.WriteSingleBigEndian(bytes.AsSpan(at), value);
}
