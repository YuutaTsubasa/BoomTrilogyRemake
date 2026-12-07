using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldMeshChecks
{
    private const int ZERO = 0, COUNT = 3, HEADER = 18, STRIDE = 36, COLOR = 12, UV = 16, FLAGS = 1;
    private const int INDICES = 3, PART = 6, SCALE = 14, ID = 17, WORD = sizeof(uint), SHORT = sizeof(ushort);
    private const int INDEX_ONE = 1, INDEX_TWO = 2, RED = 255, BAD = 4, NORMAL = 24;
    internal const uint MESH_ID = 18, MATERIAL = 24;
    private const float ONE = 1f, DOUBLE = 2f, HALF = .5f;
    private const string MESH = "MESH", INFO = "MSHH", SUB = "SMSH", PRIMITIVE = "MHDR", DATA = "MVTX", ELEMENTS = "MIDX";

    [TestMethod]
    public void DecodesScaledPositionsNormalsUvColorAndMaterial()
    {
        var mesh = HandheldMesh.Read(Fixture());
        var part = mesh.Parts.Single();
        Assert.AreEqual(MESH_ID, mesh.Id);
        Assert.AreEqual(MATERIAL, part.Material);
        CollectionAssert.AreEqual(new ushort[] { ZERO, INDEX_ONE, INDEX_TWO }, part.Indices);
        Assert.AreEqual(new HandheldVertex(Vector3.UnitX * DOUBLE, Vector3.UnitY, new(HALF, ZERO), Vector4.UnitX), part.Vertices[ZERO]);
    }

    [TestMethod]
    public void RejectsTruncatedDataInvalidIndicesAndNonfiniteVertices()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldMesh.Read(Fixture(shorter: true)));
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldMesh.Read(Fixture(last: BAD)));
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldMesh.Read(Fixture(x: float.NaN)));
    }

    [TestMethod]
    public void UsesUpForANormalWhoseSquaredLengthUnderflows()
    {
        var part = HandheldMesh.Read(Fixture(normal: Vector3.UnitX * float.Epsilon)).Parts.Single();
        Assert.AreEqual(Vector3.UnitY, part.Vertices[ZERO].Normal);
        Assert.AreEqual(Vector3.UnitX, HandheldMesh.Read(Fixture(normal: Vector3.UnitX * DOUBLE)).Parts.Single().Vertices[ZERO].Normal);
    }

    [TestMethod]
    public void UsesUpForAnAllNanNormalButRejectsPartialNansAndInfinity()
    {
        var missing = new Vector3(float.NaN);
        var part = HandheldMesh.Read(Fixture(normal: missing)).Parts.Single();
        Assert.AreEqual(Vector3.UnitY, part.Vertices[ZERO].Normal);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldMesh.Read(Fixture(normal: new Vector3(float.NaN, ONE, ZERO))));
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldMesh.Read(Fixture(normal: new Vector3(float.PositiveInfinity))));
    }

    internal static HandheldCookedChunk Fixture(bool shorter = false, ushort last = INDEX_TWO, float x = ONE, Vector3 normal = default)
    {
        var header = new byte[ID + WORD];
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(ID), MESH_ID);
        var part = new byte[HEADER];
        BinaryPrimitives.WriteUInt16LittleEndian(part.AsSpan(FLAGS), COUNT);
        BinaryPrimitives.WriteUInt16LittleEndian(part.AsSpan(INDICES), COUNT);
        BinaryPrimitives.WriteUInt32LittleEndian(part.AsSpan(PART), MATERIAL);
        BinaryPrimitives.WriteSingleLittleEndian(part.AsSpan(SCALE), DOUBLE);
        var vertices = new byte[COUNT * STRIDE - Convert.ToInt32(shorter)];
        BinaryPrimitives.WriteSingleLittleEndian(vertices, x);
        BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(NORMAL), normal.X);
        BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(NORMAL + WORD), normal.Y);
        BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(NORMAL + WORD + WORD), normal.Z);
        vertices[COLOR] = RED;
        BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(UV), HALF);
        var indices = new byte[COUNT * SHORT];
        BinaryPrimitives.WriteUInt16LittleEndian(indices.AsSpan(SHORT), INDEX_ONE);
        BinaryPrimitives.WriteUInt16LittleEndian(indices.AsSpan(SHORT + SHORT), last);
        byte[] payload = [.. _Chunk(INFO, header), .. _Chunk(SUB, [.. _Chunk(PRIMITIVE, part), .. _Chunk(DATA, vertices), .. _Chunk(ELEMENTS, indices)])];
        return new(MESH, payload);
    }

    private static byte[] _Chunk(string tag, byte[] data) => [.. Encoding.ASCII.GetBytes(tag), .. BitConverter.GetBytes(data.Length + WORD), .. data];
}
