using System.Buffers.Binary;
using System.Numerics;
using System.Text;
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
    private const string SCENE_RECIPE = "rol.scene.lyrics-tomb.asset.json", LEVEL_PREFIX = "levels/level01_lyricstomb/", LOCAL_MODEL = "%level%/props/example.cgf";
    private const string TERRAIN_FILE = "terrain/terrain.dat", MISSION_FILE = "mission_mission0.xml", TERRAIN_MODEL = "a.cgf", EXAMPLE = "example";
    private const string MODEL_FILE = "props/example.cgf", MATERIAL_FILE = "props/example.mtl", TEXTURE_FILE = "props/paint.dds", MTL = ".mtl", LIST = ", ";
    private const string LOCAL_MATERIAL = """<Material Shader="brb_illum"><Textures><Texture Map="Diffuse" File="%level%/props/paint.tif"/></Textures></Material>""";
    private const string RAISED_ENTITY = "S01_RoadPiece_01";
    private const string LOCAL_MISSION = """<Mission><Entity EntityId="1" EntityClass="GeomEntity" Geometry="%level%/props/example.cgf" Pos="1,2,3"/></Mission>""";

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
        Brush[] brushes = [new(SCENE_MODEL, -Vector3.One, Vector3.One, Matrix4x4.Identity, null), new(ABSENT_MODEL, Vector3.Zero, Vector3.Zero, Matrix4x4.Identity, null),
            new(SCENE_MODEL, Vector3.Zero, Vector3.One, raised, RAISED_ENTITY, RAISED_LAYER)];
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

    [TestMethod]
    public void SceneBakeFindsLevelLocalModelsWithTheirSiblingMaterialsAndTextures()
    {
        var chunks = CryVisibleMeshChecks.MeshFixture(INDEX_WIDTH, true);
        var node = chunks[MODEL_NODE].Data.ToArray();
        BinaryPrimitives.WriteInt32BigEndian(node.AsSpan(MATERIAL_AT), MATERIAL_CHUNK);
        chunks[MODEL_NODE] = chunks[MODEL_NODE] with { Data = node };
        var sets = chunks[SUBSETS_CHUNK].Data.ToArray();
        BinaryPrimitives.WriteInt32BigEndian(sets.AsSpan(SLOT_AT), FIRST);
        chunks[SUBSETS_CHUNK] = chunks[SUBSETS_CHUNK] with { Data = sets };
        var name = new byte[NAME_AT + NAME_LENGTH];
        Encoding.UTF8.GetBytes(EXAMPLE).CopyTo(name, NAME_AT);
        chunks[MATERIAL_CHUNK] = new CryModelChunk(FIRST, name, Version: UNVERSIONED);
        var model = CryCollisionChecks.ChunkFile(chunks.Select(p => (p.Value.Type, p.Key, p.Value.Data.ToArray())).ToArray());
        byte[] texture = [INDEX_WIDTH, MODEL_NODE];
        byte[] local = [..STREAM_MAGIC, ..Entry(LEVEL_PREFIX + TERRAIN_FILE, CryTerrainBrushChecks.Outdoor()),
            ..Entry(LEVEL_PREFIX + MISSION_FILE, Encoding.UTF8.GetBytes(LOCAL_MISSION)), ..Entry(LEVEL_PREFIX + MODEL_FILE, model),
            ..Entry(LEVEL_PREFIX + MATERIAL_FILE, Encoding.UTF8.GetBytes(LOCAL_MATERIAL)), ..Entry(LEVEL_PREFIX + TEXTURE_FILE, texture)];
        byte[] global = [..STREAM_MAGIC];
        var missing = new List<string>();
        using var recipe = File.OpenRead(Path.Combine(AppContext.BaseDirectory, RECIPES, SCENE_RECIPE));
        using var output = new MemoryStream();
        LyricSceneCook.Bake(recipe, path => path switch { TOMB => local, GLOBAL_SOURCE => global, _ => throw new InvalidDataException(path) },
            output, missing.Add);

        var scene = LyricSceneGeometry.ReadScene(SCENE_LEVEL, output.ToArray());
        CollectionAssert.Contains(missing, TERRAIN_MODEL);
        Assert.IsFalse(missing.Any(path => path.EndsWith(MTL, StringComparison.OrdinalIgnoreCase)), string.Join(LIST, missing));
        var part = scene.Meshes[LOCAL_MODEL].Single();
        CollectionAssert.AreEqual(texture, part.DiffuseImage!.Bytes.ToArray());
        Assert.AreEqual(new Vector3(SECOND, THIRD, THIRD + SECOND), scene.Brushes!.Single().Transform.Translation);

        static byte[] Entry(string path, byte[] payload) => CryArchiveChecks.EntryFixture(path, FIRST, payload.Length, ROOT, payload);
    }
}
