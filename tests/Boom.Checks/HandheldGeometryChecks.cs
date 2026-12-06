using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldGeometryChecks
{
    private const int BYTES = 94, RIGHT = 2, FORWARD = 14, POSITION = 26, SCALE = 38, FLAGS = 50, ID = 54, DEFINITION = 58, NAME = 62;
    private const int WORD = sizeof(float), ZERO = 0, ONE = 1, X = 2, Y = 3, Z = 4, OFFSET = 9;
    private const string LABEL = "Model", GEOMETRY = "GEOB";

    [TestMethod]
    public void BuildsAPositionedAndNonuniformlyScaledBasis()
    {
        var data = new byte[BYTES];
        F(RIGHT, ONE); F(FORWARD + WORD + WORD, ONE); F(POSITION, OFFSET);
        F(SCALE, X); F(SCALE + WORD, Y); F(SCALE + WORD + WORD, Z);
        data[FLAGS] = ONE;
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(ID), X);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(DEFINITION), Y);
        Encoding.ASCII.GetBytes(LABEL).CopyTo(data, NAME);
        var node = HandheldGeometryInstance.Read(data);
        Assert.AreEqual(new HandheldGeometryInstance(LABEL, X, Y, true, Matrix4x4.CreateScale(X, Y, Z) * Matrix4x4.CreateTranslation(OFFSET, ZERO, ZERO)), node);

        void F(int at, float value) => BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(at), value);
    }

    [TestMethod]
    public void DistinguishesGeometryWithoutMeshesAndRejectsBadTransforms()
    {
        Assert.IsNull(HandheldGeometry.Read(new(GEOMETRY, ReadOnlyMemory<byte>.Empty)));
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldGeometryInstance.Read(new byte[NAME]));
        var bytes = new byte[BYTES];
        BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(SCALE), float.NaN);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldGeometryInstance.Read(bytes));
    }

    [TestMethod]
    public void ReadsTheFirstMeshReferenceAndRejectsAnEmptyLod()
    {
        const string HEADER = "GEOH", LOD = "GLOD";
        const int GEOMETRY_ID_OFFSET = 25, MESH_ID_OFFSET = 1;
        var header = new byte[GEOMETRY_ID_OFFSET + WORD];
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(GEOMETRY_ID_OFFSET), X);
        var lod = new byte[MESH_ID_OFFSET + WORD];
        BinaryPrimitives.WriteUInt32LittleEndian(lod.AsSpan(MESH_ID_OFFSET), Y);
        byte[] empty = [.. Chunk(HEADER, header), .. Chunk(LOD, [])];
        byte[] complete = [.. Chunk(HEADER, header), .. Chunk(LOD, lod), .. Chunk(LOD, [])];
        Assert.AreEqual(new HandheldGeometry(X, Y), HandheldGeometry.Read(new(GEOMETRY, complete)));
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldGeometry.Read(new(GEOMETRY, empty)));

        static byte[] Chunk(string tag, byte[] payload)
        {
            var size = new byte[WORD];
            BinaryPrimitives.WriteInt32LittleEndian(size, WORD + payload.Length);
            return [.. Encoding.ASCII.GetBytes(tag), .. size, .. payload];
        }
    }
}
