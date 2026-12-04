using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Boom.Remake.Assets.Handheld;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldToyGlbChecks
{
    private const string TOY = "Toy01", ROOT = "STATIC_Toy01", WRONG = "Toy02", JSON_NODES = "nodes", JSON_NAME = "name", JSON_MATERIALS = "materials";
    private const string ASAN = "ASAN", DB = "ASDB", ASWW = "ASWW", FORM = "FORM", PROF = "PROF", GINS = "GINS", GINH = "GINH";
    private const string GEOB = "GEOB", GEOH = "GEOH", GLOD = "GLOD", MESH = "MESH", MSHH = "MSHH", SMSH = "SMSH", MHDR = "MHDR", MVTX = "MVTX", MIDX = "MIDX";
    private const string MATL = "MATL", MTLH = "MTLH";
    private const int ZERO = 0, ONE = 1, TWO = 2, THREE = 3, GLB_MAGIC = 0x46546c67, JSON_LENGTH = 12, JSON_CONTENT = 20;
    private const int WORD = sizeof(uint), SHORT = sizeof(ushort), INSTANCE = 94, NAME_OFFSET = 62, DEF = 58, RIGHT = 2, FORWARD_Z = 22, SCALE = 38;
    private const int GEO_ID = 25, MESH_ID = 17, MATERIAL_ID = 65, MAT_FLAGS = 103, MTL_SIZE = 109, PRIM_SIZE = 18, POS_SCALE = 14, VERTEX = 36;
    private const int VERTICES = 1, INDICES = 3, MATERIAL = 6;

    [TestMethod]
    public void BakesASingleTriangleIntoASelfContainedGlb()
    {
        using var source = new MemoryStream(_Archive());
        using var output = new MemoryStream();
        HandheldToyGlb.Write(source, source.Length, TOY, output);
        var bytes = output.ToArray();
        Assert.AreEqual(GLB_MAGIC, BinaryPrimitives.ReadInt32LittleEndian(bytes));
        using var doc = JsonDocument.Parse(bytes.AsMemory(JSON_CONTENT, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(JSON_LENGTH))));
        Assert.AreEqual(ROOT, doc.RootElement.GetProperty(JSON_NODES)[ZERO].GetProperty(JSON_NAME).GetString());
        Assert.AreEqual(ONE, doc.RootElement.GetProperty(JSON_MATERIALS).GetArrayLength());
    }

    [TestMethod]
    public void RejectsAnArchiveBelongingToAnotherToy()
    {
        using var source = new MemoryStream(_Archive());
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldToyGlb.Write(source, source.Length, WRONG, Stream.Null));
    }

    private static byte[] _Archive()
    {
        var gin = new byte[INSTANCE];
        Encoding.ASCII.GetBytes(ROOT).CopyTo(gin, NAME_OFFSET);
        gin[DEF] = ONE;
        Array.ForEach(new[] { RIGHT, FORWARD_Z, SCALE, SCALE + WORD, SCALE + WORD + WORD },
            at => BinaryPrimitives.WriteSingleLittleEndian(gin.AsSpan(at), ONE));
        var geo = new byte[GEO_ID + WORD];
        geo[GEO_ID] = ONE;
        var lod = new byte[ONE + WORD];
        lod[ONE] = TWO;
        var mesh = new byte[MESH_ID + WORD];
        mesh[MESH_ID] = TWO;
        var primitive = new byte[PRIM_SIZE];
        primitive[VERTICES] = THREE; primitive[INDICES] = THREE; primitive[MATERIAL] = THREE;
        BinaryPrimitives.WriteSingleLittleEndian(primitive.AsSpan(POS_SCALE), ONE);
        var vertices = new byte[THREE * VERTEX];
        BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(VERTEX), ONE);
        BinaryPrimitives.WriteSingleLittleEndian(vertices.AsSpan(TWO * VERTEX + WORD), ONE);
        var indices = new byte[THREE * SHORT];
        indices[SHORT] = ONE; indices[SHORT + SHORT] = TWO;
        var material = new byte[MTL_SIZE];
        material[MATERIAL_ID] = THREE;
        material[MAT_FLAGS] = ONE;
        return [.. _Chunk(ASAN, _Chunk(DB, [.. _Chunk(GEOB, [.. _Chunk(GEOH, geo), .. _Chunk(GLOD, lod)]),
            .. _Chunk(MESH, [.. _Chunk(MSHH, mesh), .. _Chunk(SMSH, [.. _Chunk(MHDR, primitive), .. _Chunk(MVTX, vertices), .. _Chunk(MIDX, indices)])]),
            .. _Chunk(MATL, _Chunk(MTLH, material))])), .. _Chunk(ASWW, _Chunk(FORM, _Chunk(PROF, _Chunk(GINS, _Chunk(GINH, gin)))))];
    }

    private static byte[] _Chunk(string tag, byte[] data) => [.. Encoding.ASCII.GetBytes(tag), .. BitConverter.GetBytes(data.Length + WORD), .. data];
}
