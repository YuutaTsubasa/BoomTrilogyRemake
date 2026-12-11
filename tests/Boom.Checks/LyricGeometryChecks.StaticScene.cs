using System.Numerics;
using System.Runtime.InteropServices;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class LyricGeometryChecks
{
    private const string ORIGINAL_ROOT = "\"name\":\"example\",\"nodes\":[0]";
    private const string TWO_ROOTS = "\"name\":\"example\",\"nodes\":[0,1]";
    private const string STATIC_NODES = """
        "nodes":[{"name":"ring-one","mesh":0,"matrix":[1,0,0,0,0,1,0,0,0,0,1,0,2,0,0,1]},{"mesh":0}]
        """;
    private const string STATIC_MATERIAL = "\"material\":0", STATIC_SOURCE = "\"extras\":{\"sourceMaterialId\":0}";
    private const string STATIC_UV = "\"TEXCOORD_0\":2", STATIC_COLOR = "\"COLOR_0\":4";
    private const string INDEX_VIEW = """{"buffer":0,"byteOffset":96,"byteLength":6}""";
    private const string COLOR_VIEW = """{"buffer":0,"byteOffset":104,"byteLength":48}""";
    private const string INDEX_ACCESSOR = """{"bufferView":3,"componentType":5123,"count":3,"type":"SCALAR"}""";
    private const string COLOR_ACCESSOR = """{"bufferView":4,"componentType":5126,"count":3,"type":"VEC4"}""";
    private const string STATIC_ORIGINAL_LENGTH = "\"byteLength\":102", COLOR_LENGTH = "\"byteLength\":152", SEPARATOR = ",";
    private const int COLOR_OFFSET = 104, WITH_COLORS = 152;
    private const float HALF_ALPHA = .5f;
    private const string FIXTURE_MATERIAL = "\"name\":\"objects/arch.cgf/stone/trim/7\"";

    [TestMethod]
    public void RetainsAlphaCutoffAboveOneForFullyTransparentMask()
    {
        const string MASK = "\"alphaMode\":\"MASK\",\"alphaCutoff\":2";
        var scene = StaticGlbScene.Read(LEVEL, _File(DOCUMENT.Replace(FIXTURE_MATERIAL, MASK, StringComparison.Ordinal)));
        var material = scene.Materials.Single();
        Assert.AreEqual(StaticGlbAlphaMode.Mask, material.AlphaMode);
        Assert.AreEqual((float)THIRD, material.AlphaCutoff);
    }

    [TestMethod]
    public void ReadsFlatStaticNodesWithSharedMeshAndOptionalData()
    {
        var json = DOCUMENT.Replace(ORIGINAL_ROOT, TWO_ROOTS, StringComparison.Ordinal)
            .Replace(ORIGINAL_NODE, STATIC_NODES, StringComparison.Ordinal)
            .Replace(STATIC_MATERIAL, STATIC_SOURCE, StringComparison.Ordinal);
        var scene = StaticGlbScene.Read(LEVEL, _File(json));

        Assert.AreEqual(SECOND, scene.Meshes.Length);
        Assert.AreEqual(THIRD, scene.Placements.Length);
        const string NODE = "ring-one";
        Assert.AreEqual(new StaticGlbPlacement(FIRST, Matrix4x4.CreateTranslation(Vector3.UnitX * THIRD), Name: NODE), scene.Placements[FIRST]);
        Assert.AreEqual(new StaticGlbPlacement(FIRST, Matrix4x4.Identity), scene.Placements[SECOND]);
        var primitive = scene.Meshes[FIRST][FIRST];
        Assert.AreEqual<uint?>(FIRST, primitive.SourceMaterialId);
        Assert.AreEqual(Vector3.UnitX, primitive.Vertices[SECOND].Position);
        Assert.AreEqual(Vector4.One, primitive.Vertices[FIRST].Color);
        CollectionAssert.AreEqual(new[] { FIRST, SECOND, THIRD }, primitive.Indices);
    }

    [TestMethod]
    public void PreservesExplicitPackedVertexColors()
    {
        var json = DOCUMENT.Replace(STATIC_UV, STATIC_UV + SEPARATOR + STATIC_COLOR, StringComparison.Ordinal)
            .Replace(INDEX_VIEW, INDEX_VIEW + SEPARATOR + COLOR_VIEW, StringComparison.Ordinal)
            .Replace(INDEX_ACCESSOR, INDEX_ACCESSOR + SEPARATOR + COLOR_ACCESSOR, StringComparison.Ordinal)
            .Replace(STATIC_ORIGINAL_LENGTH, COLOR_LENGTH, StringComparison.Ordinal);
        Vector4[] colors = [new(Vector3.UnitX, HALF_ALPHA), Vector4.Zero, Vector4.One];
        var bytes = _File(json, WITH_COLORS, binary => MemoryMarshal.AsBytes(colors.AsSpan()).CopyTo(binary.AsSpan(COLOR_OFFSET)));
        var primitive = StaticGlbScene.Read(LEVEL, bytes).Meshes[FIRST][FIRST];
        CollectionAssert.AreEqual(colors, primitive.Vertices.Select(vertex => vertex.Color).ToArray());
    }

    [TestMethod]
    [DataRow("\"nodes\":[{\"mesh\":9}]")]
    [DataRow("\"nodes\":[{\"mesh\":0,\"children\":[1]},{\"mesh\":0}]")]
    [DataRow("\"nodes\":[{\"mesh\":0,\"matrix\":[1,0,0,1,0,1,0,0,0,0,1,0,0,0,0,1]}]")]
    [DataRow("\"nodes\":[{\"mesh\":0,\"matrix\":[1,1,0,0,0,1,0,0,0,0,1,0,0,0,0,1]}]")]
    public void RejectsInvalidStaticPlacements(string nodes)
    {
        var json = DOCUMENT.Replace(ORIGINAL_NODE, nodes, StringComparison.Ordinal);
        Assert.ThrowsExactly<InvalidDataException>(() => StaticGlbScene.Read(LEVEL, _File(json)));
    }

    [TestMethod]
    [DataRow("\"material\":0", "\"material\":9")]
    [DataRow(FIXTURE_MATERIAL, "\"alphaMode\":\"unknown\"")]
    [DataRow(FIXTURE_MATERIAL, "\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":1}}")]
    [DataRow(FIXTURE_MATERIAL, "\"extensions\":{\"KHR_materials_unlit\":false}")]
    public void RejectsInvalidStaticMaterialReferencesAndModes(string before, string after)
    {
        var json = DOCUMENT.Replace(before, after, StringComparison.Ordinal);
        Assert.ThrowsExactly<InvalidDataException>(() => StaticGlbScene.Read(LEVEL, _File(json)));
    }

    [TestMethod]
    public void ReportsUnsupportedUvChannelBeforeLoadingTheTexture()
    {
        const string SECOND_UV = "\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":0,\"texCoord\":1}}";
        const string EXPECTED = "Static GLB diffuse textures require TEXCOORD_0.";
        var json = DOCUMENT.Replace(FIXTURE_MATERIAL, SECOND_UV, StringComparison.Ordinal);
        var exception = Assert.ThrowsExactly<InvalidDataException>(() => StaticGlbScene.Read(LEVEL, _File(json)));
        Assert.Contains(EXPECTED, exception.Message);
    }
}
