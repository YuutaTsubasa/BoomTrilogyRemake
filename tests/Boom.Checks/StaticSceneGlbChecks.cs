using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class StaticSceneGlbChecks
{
    private const string SCENE = "fixture", LEFT = "left", RIGHT = "right";
    private const string NODES = "nodes", MESHES = "meshes", MESH = "mesh", MATRIX = "matrix";
    private const string PRIMITIVES = "primitives", ATTRIBUTES = "attributes", POSITION = "POSITION", UV = "TEXCOORD_0", COLOR = "COLOR_0";
    private const string SCENES = "scenes", ACCESSORS = "accessors", COUNT = "count", BOUNDS = "max", EXTRAS = "extras";
    private const string MATERIAL = "sourceMaterialId", INDICES = "indices", VIEW_INDEX = "bufferView", VIEWS = "bufferViews", OFFSET = "byteOffset", LENGTH = "byteLength";
    private const int FIRST = 0, SECOND = 1, THIRD = 2, TRIANGLE = 3, FIELDS = 5, JSON_LENGTH_AT = 12, JSON_AT = 20, CHUNK_HEADER = 8, TRANSLATION_X = 12;
    private const int INDEX_BYTES = sizeof(ushort);
    private const uint MESH_ID = 7, MATERIAL_ID = 11, MISSING = 19;
    private const float SHIFT = 4f, WIDE_UV = 1e20f, SMALL_SCALE = 5e-5f, ROTATION = 1f;

    [TestMethod]
    public void WritesOneMeshWithTwoNodeTransformsAndPackedAttributes()
    {
        using var output = new MemoryStream();
        var mesh = _Mesh([FIRST, SECOND, THIRD]);
        var transform = Matrix4x4.CreateScale(SMALL_SCALE) * Matrix4x4.CreateRotationZ(ROTATION) * Matrix4x4.CreateTranslation(Vector3.UnitX * SHIFT);
        StaticSceneGlb.Write(output, SCENE, new Dictionary<uint, HandheldMesh> { [MESH_ID] = mesh },
            [new(LEFT, MESH_ID, Matrix4x4.Identity), new(RIGHT, MESH_ID, transform)]);
        var encoded = output.ToArray();
        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(encoded.AsSpan(JSON_LENGTH_AT));
        using var json = JsonDocument.Parse(encoded.AsMemory(JSON_AT, jsonLength));
        var root = json.RootElement;
        var nodes = root.GetProperty(NODES);
        Assert.AreEqual(THIRD, nodes.GetArrayLength());
        Assert.AreEqual(SECOND, root.GetProperty(MESHES).GetArrayLength());
        using var roots = root.GetProperty(SCENES)[FIRST].GetProperty(NODES).EnumerateArray();
        CollectionAssert.AreEqual(new[] { FIRST, SECOND }, roots.Select(i => i.GetInt32()).ToArray());
        Assert.AreEqual(FIRST, nodes[FIRST].GetProperty(MESH).GetInt32());
        Assert.AreEqual(FIRST, nodes[SECOND].GetProperty(MESH).GetInt32());
        Assert.AreEqual(transform.M12, nodes[SECOND].GetProperty(MATRIX)[SECOND].GetSingle());
        Assert.AreEqual(SHIFT, nodes[SECOND].GetProperty(MATRIX)[TRANSLATION_X].GetSingle());

        var primitive = root.GetProperty(MESHES)[FIRST].GetProperty(PRIMITIVES)[FIRST];
        Assert.AreEqual(MATERIAL_ID, primitive.GetProperty(EXTRAS).GetProperty(MATERIAL).GetUInt32());
        var accessors = root.GetProperty(ACCESSORS);
        Assert.AreEqual(FIELDS, accessors.GetArrayLength());
        var attributes = primitive.GetProperty(ATTRIBUTES);
        Assert.AreEqual(TRIANGLE, accessors[attributes.GetProperty(UV).GetInt32()].GetProperty(COUNT).GetInt32());
        Assert.AreEqual(TRIANGLE, accessors[attributes.GetProperty(COLOR).GetInt32()].GetProperty(COUNT).GetInt32());
        var position = accessors[attributes.GetProperty(POSITION).GetInt32()];
        Assert.AreEqual(Vector3.One.X, position.GetProperty(BOUNDS)[FIRST].GetSingle());

        var indices = accessors[primitive.GetProperty(INDICES).GetInt32()];
        var view = root.GetProperty(VIEWS)[indices.GetProperty(VIEW_INDEX).GetInt32()];
        var indexStart = JSON_AT + jsonLength + CHUNK_HEADER + view.GetProperty(OFFSET).GetInt32();
        Assert.AreEqual(TRIANGLE * INDEX_BYTES, view.GetProperty(LENGTH).GetInt32());
        Assert.AreEqual((ushort)THIRD, BinaryPrimitives.ReadUInt16LittleEndian(encoded.AsSpan(indexStart + THIRD * INDEX_BYTES)));
    }

    [TestMethod]
    public void RejectsMissingMeshesAndInvalidTrianglesWithoutWriting()
    {
        using var output = new MemoryStream();
        var meshes = new Dictionary<uint, HandheldMesh> { [MESH_ID] = _Mesh([FIRST, SECOND, (ushort)MISSING]) };
        Assert.ThrowsExactly<InvalidDataException>(() => StaticSceneGlb.Write(output, SCENE, meshes, [new(LEFT, MISSING, Matrix4x4.Identity)]));
        Assert.ThrowsExactly<InvalidDataException>(() => StaticSceneGlb.Write(output, SCENE, meshes, [new(LEFT, MESH_ID, Matrix4x4.Identity)]));
        Assert.AreEqual((long)FIRST, output.Length);
    }

    [TestMethod]
    public void RejectsShearAndPerspectiveWithoutWriting()
    {
        using var output = new MemoryStream();
        var meshes = new Dictionary<uint, HandheldMesh> { [MESH_ID] = _Mesh([FIRST, SECOND, THIRD]) };
        var shear = Matrix4x4.Identity with { M12 = SHIFT };
        var perspective = Matrix4x4.Identity with { M14 = SHIFT };
        Assert.ThrowsExactly<InvalidDataException>(() => StaticSceneGlb.Write(output, SCENE, meshes, [new(LEFT, MESH_ID, shear)]));
        Assert.ThrowsExactly<InvalidDataException>(() => StaticSceneGlb.Write(output, SCENE, meshes, [new(LEFT, MESH_ID, perspective)]));
        Assert.AreEqual((long)FIRST, output.Length);
    }

    private static HandheldMesh _Mesh(ushort[] indices)
    {
        HandheldVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector2.Zero, Vector4.One),
            new(Vector3.UnitX, Vector3.UnitZ, Vector2.UnitX * WIDE_UV, Vector4.One),
            new(Vector3.UnitY, Vector3.UnitZ, Vector2.UnitY, Vector4.One)
        ];
        return new(MESH_ID, [new(MATERIAL_ID, vertices, indices)]);
    }
}
