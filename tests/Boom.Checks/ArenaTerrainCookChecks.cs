using System.Numerics;
using System.Text;
using Boom.Remake.Assets.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ArenaTerrainCookChecks
{
    private const string RECIPE = """{"level":"test","precedingMovie":"last film","horizontalRadius":40,"staticEntities":["rock"]}""";
    private const string NODES = """
        <Node Id="20" Class="entity:ProximityTrigger" EntityGUID_64="zone"/>
        <Node Id="21" Class="Time:FrameDelay"/><Node Id="22" Class="BRB:SelectCharacters"><Inputs Sonic="0"/></Node>
        <Node Id="23" Class="BRB:GetBRBPlayer"/><Node Id="24" Class="BRB:BeamPlayer"/>
        <Node Id="25" Class="entity:TagPoint" EntityGUID_64="spawn"/></Nodes>
        """;
    private const string EDGES = """
        <Edge enabled="1" nodeOut="20" portOut="Enter" nodeIn="21" portIn="in"/>
        <Edge enabled="1" nodeOut="21" portOut="out" nodeIn="1" portIn="in1"/>
        <Edge enabled="1" nodeOut="3" portOut="FadedOut" nodeIn="22" portIn="Update"/>
        <Edge enabled="1" nodeOut="22" portOut="Done" nodeIn="23" portIn="update"/>
        <Edge enabled="1" nodeOut="23" portOut="Sonic" nodeIn="24" portIn="Beam"/>
        <Edge enabled="1" nodeOut="25" portOut="pos" nodeIn="24" portIn="Position"/></Edges>
        """;
    private const string ENTITIES = """
        <Entity EntityId="20" EntityGuid="zone" EntityClass="ProximityTrigger"><Properties DimX="2" DimY="2" DimZ="2"/></Entity>
        <Entity EntityId="21" EntityGuid="spawn" EntityClass="TagPoint"/>
        <Entity EntityId="22" EntityClass="GeomEntity" Name="rock" Geometry="a.cgf"/></Mission>
        """;
    private const string END_NODES = "</Nodes>", END_EDGES = "</Edges>", END_MISSION = "</Mission>";
    private const string PREFIX = "levels/test", LAND = "terrain", TERRAIN = "terrain.dat", MISSION = "mission_mission0.xml", AREAS = "areasmission0.bai", MODEL = "a.cgf";
    private const int AREA_VERSION = 23, AREA_HEADER = 28, FACES = 2, HEIGHT = 3, ZERO = 0;
    private const string ARCHIVE = "level.stream";

    [TestMethod]
    public void CombinesAnOutdoorPhysicsMeshAndAStaticMissionEntityInWorldCoordinates()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var level = Path.Combine(root.FullName, PREFIX);
            var land = Path.Combine(level, LAND);
            Directory.CreateDirectory(land);
            var mission = ArenaBattleChecks.Scene.Replace(END_NODES, NODES).Replace(END_EDGES, EDGES).Replace(END_MISSION, ENTITIES);
            File.WriteAllText(Path.Combine(level, MISSION), mission);
            var areas = new byte[AREA_HEADER];
            areas[ZERO] = AREA_VERSION;
            File.WriteAllBytes(Path.Combine(level, AREAS), areas);
            File.WriteAllBytes(Path.Combine(land, TERRAIN), CryTerrainBrushChecks.Outdoor());
            File.WriteAllBytes(Path.Combine(root.FullName, MODEL), CryCollisionChecks.EmbeddedModel());
            using var recipe = new MemoryStream(Encoding.UTF8.GetBytes(RECIPE));
            var cooked = ArenaTerrainCook.Read(root.FullName, recipe);
            Assert.HasCount(FACES, cooked.Faces);
            Assert.IsEmpty(cooked.Leashes);
            Assert.AreEqual((float)HEIGHT, cooked.Height(new(FACES, FACES, ZERO), ZERO, HEIGHT));
            Assert.AreEqual((float)ZERO, cooked.Height(Vector3.UnitX, ZERO, HEIGHT));
            var archive = Path.Combine(root.FullName, ARCHIVE);
            File.WriteAllBytes(archive, CryArchiveChecks.PackDirectory(root.FullName));
            recipe.Position = ZERO;
            using var fromArchive = new MemoryStream();
            ArenaTerrainCook.Read(archive, recipe).Write(fromArchive);
            using var fromFiles = new MemoryStream();
            cooked.Write(fromFiles);
            CollectionAssert.AreEqual(fromFiles.ToArray(), fromArchive.ToArray());
        }
        finally
        {
            root.Delete(true);
        }
    }
}
