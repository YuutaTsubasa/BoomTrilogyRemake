using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class LyricGeometryChecks
{
    private const int ROOT_JOINT = 321, SKIN_CHUNK = 10, VERTEX_CHUNK = 11, MAP_CHUNK = 12, MATERIAL_CHUNK = 13, UNVERSIONED = 0;
    private const int MODEL_NODE = 7, SUBSETS_CHUNK = 2, MATERIAL_AT = 76, NAME_AT = 8, SLOT_AT = 32, NAME_LENGTH = 128, INDEX_WIDTH = 2;
    private const string PAINT = "paint", PAINT_MTL = "objects/characters/1_heroes/sonic/paint.mtl", DIFFUSE = "art/paint.dds";
    private const string SKIN_FILE = "objects/characters/1_heroes/sonic/sonic.chr", MOTION_FILE = "animations/characters/1_heroes/sonic/sonic.dba";
    private const string GLOBAL_SOURCE = "/content/Sonic_Crytek/global_textures.wiiu.stream", HERO_SOURCE = "/content/Sonic_Crytek/heroes.wiiu.stream";
    private const string ENEMY_RECIPE = "commando-swordsman", ENEMY_NAME = "commando_swordsman";
    private const string ENEMY_MODEL = "objects/characters/3_grunts/commando_swordsman/commando_swordsman.chr";
    private const string ENEMY_MOTION = "animations/characters/3_grunts/commando_swordsman/commando_swordsman.dba";
    private const string ENEMY_PAINT = "objects/characters/3_grunts/commando_swordsman/paint.mtl";
    private const string SONIC_LINK = "rol.model.sonic", SWORDSMAN_LINK = "rol.model.commando-swordsman", STAGE_ENEMY = "BrbCommando|Swordsman";
    private const string SKIN_MATERIAL = """<Material Shader="brb_illum"><Textures><Texture Map="Diffuse" File="art/paint.tif"/></Textures></Material>""";

    [TestMethod]
    [DataRow(SONIC, SONIC, SKIN_FILE, MOTION_FILE, PAINT_MTL)]
    [DataRow(ENEMY_RECIPE, ENEMY_NAME, ENEMY_MODEL, ENEMY_MOTION, ENEMY_PAINT)]
    public void BakesTheOriginalCharacterMotionAndSharedSkinTextureFromOneRecipe(string recipeId, string actorName, string modelPath, string motionPath, string materialPath)
    {
        var skin = CryCharacterSkinChecks.SkinFixture();
        var chunks = CryVisibleMeshChecks.MeshFixture(INDEX_WIDTH, true);
        chunks[SKIN_CHUNK] = new CryModelChunk(CryCharacterSkin.BONE_DESCRIPTORS, skin.Item1, Version: UNVERSIONED);
        chunks[VERTEX_CHUNK] = new CryModelChunk(CryCharacterSkin.INTERNAL_VERTICES, skin.Item2, Version: UNVERSIONED);
        chunks[MAP_CHUNK] = new CryModelChunk(CryCharacterSkin.EXTERNAL_VERTEX_MAP, skin.Item3, Version: UNVERSIONED);
        var node = chunks[MODEL_NODE].Data.ToArray();
        BinaryPrimitives.WriteInt32BigEndian(node.AsSpan(MATERIAL_AT), MATERIAL_CHUNK);
        chunks[MODEL_NODE] = chunks[MODEL_NODE] with { Data = node };
        var sets = chunks[SUBSETS_CHUNK].Data.ToArray();
        BinaryPrimitives.WriteInt32BigEndian(sets.AsSpan(SLOT_AT), FIRST);
        chunks[SUBSETS_CHUNK] = chunks[SUBSETS_CHUNK] with { Data = sets };
        var name = new byte[NAME_AT + NAME_LENGTH];
        Encoding.UTF8.GetBytes(PAINT).CopyTo(name, NAME_AT);
        chunks[MATERIAL_CHUNK] = new CryModelChunk(FIRST, name, Version: UNVERSIONED);
        var chr = CryCollisionChecks.ChunkFile(chunks.Select(p => (p.Value.Type, p.Key, p.Value.Data.ToArray())).ToArray());
        byte[] image = [INDEX_WIDTH, MODEL_NODE];
        byte[] local = [..STREAM_MAGIC, ..Entry(modelPath, chr), ..Entry(materialPath, Encoding.UTF8.GetBytes(SKIN_MATERIAL))];
        byte[] global = [..STREAM_MAGIC, ..Entry(DIFFUSE, image)];
        byte[] heroes = [..STREAM_MAGIC, ..Entry(motionPath, DbaLibraryChecks.BindClip(ROOT_JOINT, COOK_END))];
        var opened = new List<string>();
        using var recipe = _HeroRecipe(recipeId);
        using var output = new MemoryStream();
        LyricHeroCook.Bake(recipe, path =>
        {
            opened.Add(path);
            return path switch { TOMB => local, GLOBAL_SOURCE => global, HERO_SOURCE => heroes, _ => throw new InvalidDataException(path) };
        }, diffuse =>
        {
            CollectionAssert.AreEqual(image, diffuse.Bytes.ToArray());
            return image;
        }, output);
        CollectionAssert.AreEqual(new[] { TOMB, GLOBAL_SOURCE, HERO_SOURCE }, opened);
        var isPlayer = actorName == SONIC;
        var kind = isPlayer ? actorName : STAGE_ENEMY;
        var reads = FIRST;
        var cast = new LyricOpeningCast(id =>
        {
            Assert.AreEqual(isPlayer ? SONIC_LINK : SWORDSMAN_LINK, id);
            ++reads;
            return output.ToArray();
        });
        var actor = cast.Find(kind);
        Assert.AreSame(actor, cast.Find(kind));
        Assert.AreEqual(SECOND, reads);
        Assert.AreEqual(PAINT, actor.Parts.Single().Material);
        Assert.AreEqual(DIFFUSE, actor.Parts.Single().DiffuseImage!.Name);
        Assert.AreEqual((uint)ROOT_JOINT, actor.Bones.First().Id);
        Assert.IsTrue(actor.Clips!.Single().Pose.Value.Tracks.ContainsKey(ROOT_JOINT));

        static byte[] Entry(string path, byte[] payload) => CryArchiveChecks.EntryFixture(path, FIRST, payload.Length, ROOT, payload);
    }
}
