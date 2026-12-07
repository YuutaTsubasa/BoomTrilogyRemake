using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Images;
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
    private const uint SECOND_MATERIAL = 12, HIDDEN_MATERIAL = 13, DIFFUSE = 21;
    private const byte ADDITIVE = 3, CULL = 2;
    private const string IMAGES = "images", TEXTURES = "textures", MATERIALS = "materials", MATERIAL_SLOT = "material", ALPHA = "alphaMode";
    private const string BLEND = "BLEND", EXTENSIONS = "extensions", UNLIT = "KHR_materials_unlit", CULL_MODE = "cullMode", BLEND_MODE = "blendMode";
    private const string PBR = "pbrMetallicRoughness", BASE_TEXTURE = "baseColorTexture", INDEX = "index", TARGET = "target";
    private const float VERTEX_ALPHA = .5f;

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

    [TestMethod]
    public void WritesSharedPngAndRetainsDistinctMaterialStates()
    {
        using var output = new MemoryStream();
        var source = _Mesh([FIRST, SECOND, THIRD]).Parts.Single();
        var tint = new Vector4(Vector3.UnitX, VERTEX_ALPHA);
        source.Vertices[FIRST] = source.Vertices[FIRST] with { Color = tint };
        var meshes = new Dictionary<uint, HandheldMesh>
        {
            [MESH_ID] = new(MESH_ID, [source, source with { Material = SECOND_MATERIAL }, source with { Material = HIDDEN_MATERIAL }]),
            [MISSING] = new(MISSING, [source with { Material = HIDDEN_MATERIAL }])
        };
        var headers = new Dictionary<uint, HandheldMaterialHeader>
        {
            [MATERIAL_ID] = new(MATERIAL_ID, DIFFUSE, Vector4.One, Hidden: false, Lit: false, ADDITIVE, CULL),
            [SECOND_MATERIAL] = new(SECOND_MATERIAL, DIFFUSE, Vector4.One, Hidden: false, Lit: true, FIRST, FIRST),
            [HIDDEN_MATERIAL] = new(HIDDEN_MATERIAL, MISSING, Vector4.One, Hidden: true, Lit: true, FIRST, FIRST)
        };
        var rgba = new RgbaImage(SECOND, SECOND, [byte.MaxValue, byte.MinValue, byte.MinValue, byte.MaxValue]);
        var png = PngImage.Encode(rgba);
        var textures = new Dictionary<uint, RgbaImage> { [DIFFUSE] = rgba };
        StaticSceneNode[] nodes = [new(LEFT, MESH_ID, Matrix4x4.Identity), new(RIGHT, MISSING, Matrix4x4.Identity)];
        StaticSceneGlb.Write(output, SCENE, meshes, nodes, headers, textures);
        var encoded = output.ToArray();
        var jsonLength = BinaryPrimitives.ReadInt32LittleEndian(encoded.AsSpan(JSON_LENGTH_AT));
        using var json = JsonDocument.Parse(encoded.AsMemory(JSON_AT, jsonLength));
        var root = json.RootElement;
        Assert.AreEqual(SECOND, root.GetProperty(NODES).GetArrayLength());
        Assert.AreEqual(SECOND, root.GetProperty(MESHES).GetArrayLength());
        var materials = root.GetProperty(MATERIALS);
        Assert.AreEqual(THIRD, materials.GetArrayLength());
        var additive = materials[FIRST];
        Assert.AreEqual(BLEND, additive.GetProperty(ALPHA).GetString());
        Assert.IsTrue(additive.GetProperty(EXTENSIONS).TryGetProperty(UNLIT, out _));
        Assert.AreEqual(CULL, additive.GetProperty(EXTRAS).GetProperty(CULL_MODE).GetByte());
        Assert.AreEqual(ADDITIVE, additive.GetProperty(EXTRAS).GetProperty(BLEND_MODE).GetByte());
        Assert.AreEqual(FIRST, additive.GetProperty(PBR).GetProperty(BASE_TEXTURE).GetProperty(INDEX).GetInt32());
        Assert.AreEqual(FIRST, materials[SECOND].GetProperty(PBR).GetProperty(BASE_TEXTURE).GetProperty(INDEX).GetInt32());
        Assert.AreEqual(SECOND, root.GetProperty(TEXTURES).GetArrayLength());
        var primitives = root.GetProperty(MESHES)[FIRST].GetProperty(PRIMITIVES);
        Assert.AreEqual(THIRD, primitives.GetArrayLength());
        Assert.AreEqual(SECOND, primitives[SECOND].GetProperty(MATERIAL_SLOT).GetInt32());

        var images = root.GetProperty(IMAGES);
        Assert.AreEqual(SECOND, images.GetArrayLength());
        var image = root.GetProperty(VIEWS)[images[FIRST].GetProperty(VIEW_INDEX).GetInt32()];
        Assert.IsFalse(image.TryGetProperty(TARGET, out _));
        var start = JSON_AT + jsonLength + CHUNK_HEADER + image.GetProperty(OFFSET).GetInt32();
        CollectionAssert.AreEqual(png, encoded.AsSpan(start, image.GetProperty(LENGTH).GetInt32()).ToArray());
        var scene = StaticGlbScene.Read(SCENE, encoded);
        var decoded = scene.Meshes.Single();
        Assert.AreEqual(tint, decoded[FIRST].Vertices[FIRST].Color);
        Assert.AreEqual(new Vector4(Vector3.One, VERTEX_ALPHA), decoded[SECOND].Vertices[FIRST].Color);
        Assert.AreEqual<int?>(FIRST, decoded[FIRST].Material);
        Assert.AreEqual<int?>(SECOND, decoded[SECOND].Material);
        var nearMaterial = scene.Materials[FIRST];
        Assert.AreEqual(StaticGlbAlphaMode.Blend, nearMaterial.AlphaMode);
        Assert.IsTrue(nearMaterial.Unlit);
        Assert.IsTrue(nearMaterial.DoubleSided);
        Assert.AreEqual(Vector4.One, nearMaterial.Tint);
        Assert.AreEqual<byte?>(ADDITIVE, nearMaterial.SourceBlendMode);
        Assert.AreEqual<byte?>(CULL, nearMaterial.SourceCullMode);
        Assert.AreEqual<uint?>(MATERIAL_ID, nearMaterial.SourceMaterialId);
        var nearPng = nearMaterial.DiffusePng.GetValueOrDefault();
        CollectionAssert.AreEqual(png, nearPng.ToArray());
        Assert.AreEqual(nearPng, scene.Materials[SECOND].DiffusePng.GetValueOrDefault());
        Assert.AreEqual(StaticGlbAlphaMode.Opaque, scene.Materials[SECOND].AlphaMode);
        Assert.IsFalse(scene.Materials[SECOND].Unlit);

        using var invalid = new MemoryStream();
        textures[DIFFUSE] = new(SECOND, SECOND, []);
        Assert.ThrowsExactly<InvalidDataException>(() => StaticSceneGlb.Write(invalid, SCENE, meshes, nodes, headers, textures));
        textures[DIFFUSE] = new(SECOND, SECOND, null!);
        Assert.ThrowsExactly<InvalidDataException>(() => StaticSceneGlb.Write(invalid, SCENE, meshes, nodes, headers, textures));
        Assert.AreEqual((long)FIRST, invalid.Length);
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
