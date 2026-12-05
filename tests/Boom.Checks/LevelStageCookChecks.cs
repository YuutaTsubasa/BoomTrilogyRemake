using System.Text;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LevelStageCookChecks
{
    private const string RECIPE = """{"level":"test","staticEntities":[]}""";
    private const string SPAWNED = """<Mission><Entity EntityId="1" EntityClass="SpawnPoint" Name="SpawnPoint" Pos="1,2,3"/><Entity EntityId="2" EntityClass="BRBCrown" Name="Crown" Pos="4,5,6"><Properties b_collectible="1" s_stat="L01_S06_Crown_01"/></Entity></Mission>""";
    private const string NOWHERE = "<Mission/>", LEVEL = "test", CROWN = "L01_S06_Crown_01", DISC = "/content/Sonic_Crytek/Levels/test.wiiu.stream";
    private const string LINK = """{"version":1,"id":"{0}","game":"rol","kind":"{1}","source":"/content/Sonic_Crytek/Levels/test.wiiu.stream","format":"json","parameters":{}}""";
    private const string NAMED = "rol.level.test", MISNAMED = "rol.level.other", STAGE_KIND = "level-stage", SCENE_KIND = "scene", ID_SLOT = "{0}", KIND_SLOT = "{1}";
    private const long START = 0;
    private const string PREFIX = "levels/test", LAND = "terrain", TERRAIN = "terrain.dat", MISSION = "mission_mission0.xml", MODEL = "a.cgf";

    [TestMethod]
    public void ACookedStageReadsBackAndALevelWithoutArrivalsFailsToCook()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var stage = _Cook(root, SPAWNED);
            using var cooked = new MemoryStream();
            stage.Write(cooked);
            cooked.Position = START;
            var read = LevelStage.Read(cooked);
            Assert.AreEqual(LEVEL, read.Level);
            Assert.AreEqual(LevelStage.LEVEL_START, read.Arrivals.Single().Savepoint);
            Assert.AreEqual(CROWN, read.Crowns.Single().Stat);

            var error = Assert.Throws<InvalidDataException>(() => _Cook(root, NOWHERE));
            StringAssert.Contains(error.Message, LEVEL);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [TestMethod]
    public void ALinkedStageCooksFromItsDiscArchiveUnderItsLevelName()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            _Cook(root, SPAWNED);
            var archive = CryArchiveChecks.PackDirectory(root.FullName);
            var stage = LevelStageCook.Read(_Link(NAMED, STAGE_KIND), path => path == DISC ? archive : throw new FileNotFoundException(path));

            Assert.AreEqual(LEVEL, stage.Level);
            Assert.AreEqual(LevelStage.LEVEL_START, stage.Arrivals.Single().Savepoint);
            Assert.AreEqual(CROWN, stage.Crowns.Single().Stat);
            Assert.Throws<InvalidDataException>(() => LevelStageCook.Read(_Link(MISNAMED, STAGE_KIND), _ => archive));
            Assert.Throws<InvalidDataException>(() => LevelStageCook.Read(_Link(NAMED, SCENE_KIND), _ => archive));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [TestMethod]
    [DataRow("Hub01_ExcavationSite", "rol.level.hub01-excavationsite")]
    [DataRow("Road_H1-R2", "rol.level.road-h1-r2")]
    [DataRow("level01_lyricstomb", "rol.level.level01-lyricstomb")]
    public void ExitLevelNamesMapToTheirLinkedStageIds(string level, string id) => Assert.AreEqual(id, LevelStage.AssetId(level));

    private static MemoryStream _Link(string id, string kind) => new(Encoding.UTF8.GetBytes(LINK.Replace(ID_SLOT, id).Replace(KIND_SLOT, kind)));

    private static LevelStage _Cook(DirectoryInfo root, string mission)
    {
        var level = Path.Combine(root.FullName, PREFIX);
        var land = Path.Combine(level, LAND);
        Directory.CreateDirectory(land);
        File.WriteAllText(Path.Combine(level, MISSION), mission);
        File.WriteAllBytes(Path.Combine(land, TERRAIN), CryTerrainBrushChecks.Outdoor());
        File.WriteAllBytes(Path.Combine(root.FullName, MODEL), CryCollisionChecks.EmbeddedModel());
        using var recipe = new MemoryStream(Encoding.UTF8.GetBytes(RECIPE));
        return LevelStageCook.Read(root.FullName, recipe);
    }
}
