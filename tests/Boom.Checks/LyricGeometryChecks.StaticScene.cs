using System.Numerics;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class LyricGeometryChecks
{
    private const string ORIGINAL_ROOT = "\"name\":\"example\",\"nodes\":[0]";
    private const string TWO_ROOTS = "\"name\":\"example\",\"nodes\":[0,1]";
    private const string STATIC_NODES = """
        "nodes":[{"mesh":0,"matrix":[1,0,0,0,0,1,0,0,0,0,1,0,2,0,0,1]},{"mesh":0}]
        """;
    private const string STATIC_MATERIAL = "\"material\":0", STATIC_SOURCE = "\"extras\":{\"sourceMaterialId\":0}";

    [TestMethod]
    public void ReadsFlatStaticNodesWithSharedMeshAndOptionalData()
    {
        var json = DOCUMENT.Replace(ORIGINAL_ROOT, TWO_ROOTS, StringComparison.Ordinal)
            .Replace(ORIGINAL_NODE, STATIC_NODES, StringComparison.Ordinal)
            .Replace(STATIC_MATERIAL, STATIC_SOURCE, StringComparison.Ordinal);
        var scene = StaticGlbScene.Read(LEVEL, _File(json));

        Assert.AreEqual(SECOND, scene.Meshes.Length);
        Assert.AreEqual(THIRD, scene.Placements.Length);
        Assert.AreEqual(new StaticGlbPlacement(FIRST, Matrix4x4.CreateTranslation(Vector3.UnitX * THIRD)), scene.Placements[FIRST]);
        Assert.AreEqual(new StaticGlbPlacement(FIRST, Matrix4x4.Identity), scene.Placements[SECOND]);
        var primitive = scene.Meshes[FIRST][FIRST];
        Assert.AreEqual<uint?>(FIRST, primitive.SourceMaterialId);
        Assert.AreEqual(Vector3.UnitX, primitive.Vertices[SECOND].Position);
        Assert.AreEqual(Vector4.One, primitive.Vertices[FIRST].Color);
        CollectionAssert.AreEqual(new[] { FIRST, SECOND, THIRD }, primitive.Indices);
    }

    [TestMethod]
    [DataRow("\"nodes\":[{\"mesh\":9}]")]
    [DataRow("\"nodes\":[{\"mesh\":0,\"children\":[1]},{\"mesh\":0}]")]
    [DataRow("\"nodes\":[{\"mesh\":0,\"matrix\":[1,0,0,1,0,1,0,0,0,0,1,0,0,0,0,1]}]")]
    public void RejectsInvalidStaticPlacements(string nodes)
    {
        var json = DOCUMENT.Replace(ORIGINAL_NODE, nodes, StringComparison.Ordinal);
        Assert.ThrowsExactly<InvalidDataException>(() => StaticGlbScene.Read(LEVEL, _File(json)));
    }
}
