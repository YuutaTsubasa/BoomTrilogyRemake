using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class LyricGeometryChecks
{
    private const string RECIPES = "recipes", HERO_RECIPE = "rol.model.{0}.asset.json";
    private const string SONIC = "Sonic", TAILS = "Tails", KNUCKLES = "Knuckles", AMY = "Amy";
    private const string TOMB = "/content/Sonic_Crytek/Levels/level01_lyricstomb.wiiu.stream";
    private const string DATABASE = "animations/characters/1_heroes/{0}/{0}.dba";
    private const int ENTRY_HEADER = 16, EXPANDED_SIZE = 4;
    private static readonly byte[] STREAM_MAGIC = "strm"u8.ToArray();

    [TestMethod]
    [DataRow(SONIC)]
    [DataRow(TAILS)]
    [DataRow(KNUCKLES)]
    [DataRow(AMY)]
    public void SelectsTheDatabaseNamedByEachShippedHeroRecipe(string hero)
    {
        using var link = _HeroRecipe(hero);
        using var output = new MemoryStream();
        var archive = _MotionArchive(hero);
        LyricMotionRecipe.Bake(link, path =>
        {
            Assert.AreEqual(TOMB, path);
            return archive;
        }, _RigFile(MARKER, name: hero), output);
        var rig = LyricHeroAsset.Read(hero, output.ToArray())!;
        Assert.IsTrue(rig.Clips!.Single().Pose.Value.Tracks.ContainsKey(HIP));
    }

    [TestMethod]
    public void RejectsAMismatchedRigOrAnArchiveWithoutTheSelectedHero()
    {
        using var rigRecipe = _HeroRecipe(SONIC);
        using var missingRecipe = _HeroRecipe(SONIC);
        var rig = _RigFile(MARKER, name: TAILS);
        Assert.ThrowsExactly<InvalidDataException>(() => LyricMotionRecipe.Bake(rigRecipe, _ => _MotionArchive(SONIC), rig, Stream.Null));
        Assert.ThrowsExactly<InvalidDataException>(() => LyricMotionRecipe.Bake(missingRecipe, _ => _MotionArchive(TAILS), rig, Stream.Null));
    }

    private static FileStream _HeroRecipe(string hero) => File.OpenRead(Path.Combine(AppContext.BaseDirectory,
        RECIPES, string.Format(HERO_RECIPE, hero.ToLowerInvariant())));

    private static byte[] _MotionArchive(string hero)
    {
        var data = DbaLibraryChecks.BindClip(HIP, COOK_END);
        var header = new byte[ENTRY_HEADER];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(EXPANDED_SIZE), data.Length);
        var name = string.Format(DATABASE, hero.ToLowerInvariant());
        return [..STREAM_MAGIC, ..header, ..Encoding.UTF8.GetBytes(name), byte.MinValue, ..data];
    }
}
