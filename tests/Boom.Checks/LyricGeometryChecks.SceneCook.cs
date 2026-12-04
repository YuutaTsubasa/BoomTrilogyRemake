using System.Buffers.Binary;
using System.Numerics;
using System.Xml.Linq;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class LyricGeometryChecks
{
    private const string SCENE_LEVEL = "level01_lyricstomb", SCENE_MODEL = "objects/props/arch.cgf", ABSENT_MODEL = "objects/props/absent.cgf";
    private const string PROP = "objects/gameplay_assets/ring.cgf", SCENE_TEXTURE = "art/paint.dds";
    private const int RAISED_LAYER = 3;

    [TestMethod]
    public void SceneCookKeepsPlacedBrushesPropsTexturesAndOriginalLightThroughTheGlb()
    {
        var chunks = CryVisibleMeshChecks.MeshFixture(INDEX_WIDTH, true);
        var sets = chunks[SUBSETS_CHUNK].Data.ToArray();
        BinaryPrimitives.WriteInt32BigEndian(sets.AsSpan(SLOT_AT), FIRST);
        chunks[SUBSETS_CHUNK] = chunks[SUBSETS_CHUNK] with { Data = sets };
        var model = CryCollisionChecks.ChunkFile(chunks.Select(p => (p.Value.Type, p.Key, p.Value.Data.ToArray())).ToArray());
        byte[] texture = [INDEX_WIDTH, MODEL_NODE];
        var raised = Matrix4x4.CreateRotationZ(MathF.PI) * Matrix4x4.CreateTranslation(Vector3.UnitZ);
        Brush[] brushes = [new(SCENE_MODEL, -Vector3.One, Vector3.One, Matrix4x4.Identity), new(ABSENT_MODEL, Vector3.Zero, Vector3.Zero, Matrix4x4.Identity),
            new(SCENE_MODEL, Vector3.Zero, Vector3.One, raised, RAISED_LAYER)];
        var light = new LyricSceneLight(-Vector3.UnitZ, Vector3.One, Vector3.UnitY, Vector3.UnitX);
        var missing = new List<string>();
        using var output = new MemoryStream();
        LyricSceneCook.Write(SCENE_LEVEL, light, brushes, [PROP, SCENE_MODEL], path => path == ABSENT_MODEL ? null : (ReadOnlyMemory<byte>?)model,
            _ => XElement.Parse(SKIN_MATERIAL), path => path == SCENE_TEXTURE ? (ReadOnlyMemory<byte>?)texture : null, output, missing.Add);

        var scene = LyricSceneGeometry.ReadScene(SCENE_LEVEL, output.ToArray());
        CollectionAssert.AreEqual(new[] { ABSENT_MODEL }, missing);
        CollectionAssert.AreEquivalent(new[] { SCENE_MODEL, PROP }, scene.Meshes.Keys.ToArray());
        Assert.AreEqual(light, scene.Light);
        CollectionAssert.AreEqual(new[] { brushes[FIRST], brushes[THIRD] }, scene.Brushes);
        var part = scene.Meshes[SCENE_MODEL].Single();
        Assert.AreEqual(SCENE_TEXTURE, part.DiffuseImage!.Name);
        Assert.IsTrue(part.DiffuseImage.IsDds);
        CollectionAssert.AreEqual(texture, part.DiffuseImage.Bytes.ToArray());
        CollectionAssert.AreEqual(new[] { FIRST, SECOND, THIRD }, part.Indices);
    }

    [TestMethod]
    public void SceneWithoutOriginalLightReadsNoLight()
    {
        using var output = new MemoryStream();
        LyricSceneCook.Write(SCENE_LEVEL, null, [], [], _ => null, _ => null, _ => null, output);
        var scene = LyricSceneGeometry.ReadScene(SCENE_LEVEL, output.ToArray());
        Assert.IsNull(scene.Light);
        Assert.IsEmpty(scene.Brushes!);
        Assert.IsEmpty(scene.Meshes);
    }
}
