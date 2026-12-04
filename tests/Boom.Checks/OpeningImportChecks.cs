using System.Numerics;
using System.Text;
using Boom.Remake.Assets.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class OpeningImportChecks
{
    private const string MOVIE = "test film", MUSIC = "test music", ROAD = "test road";
    private const string MISSION = """
        <Mission><Objects>
          <Entity EntityClass="SpawnPoint" EntityId="1" Pos="10,0,0"/>
          <Entity EntityClass="AreaBox" EntityId="2" Pos="10,0,0">
            <Area BoxMin="-1,-1,-1" BoxMax="1,1,1"><Entities><Entity Id="3"/></Entities></Area>
          </Entity>
          <Entity EntityClass="AreaTrigger" EntityId="3" EntityGuid="AB"/>
          <Entity EntityClass="Parent" EntityId="4" Pos="13,0,0" Scale="2,2,2"/>
          <Entity EntityClass="TagPoint" EntityId="5" EntityGuid="CD" ParentId="4" Pos="0,6,0"/>
          <Entity EntityClass="ProximityTrigger" EntityId="6" EntityGuid="EF" ParentId="4" Pos="0,5,0"
                  Rotate="0.70710678,0,0,0.70710678"><Properties DimX="3" DimY="0.5" DimZ="2"/></Entity>
          <Entity EntityClass="Controller" EntityId="7">
            <FlowGraph enabled="1"><Nodes>
              <Node Id="1" Class="entity:AreaTrigger" EntityGUID_64="ab"/>
              <Node Id="2" Class="UI:Events:BRB_MainMenu:BRB_GameReady"/>
              <Node Id="3" Class="Logic:All"/>
              <Node Id="4" Class="Animations:PlayBinkFMV"><Inputs video="test film"/></Node>
              <Node Id="5" Class="Music:BrbMusicCue"><Inputs CueName="test music"/></Node>
              <Node Id="6" Class="BRB:GetBRBPlayer"/>
              <Node Id="7" Class="BRB:BeamPlayer"/>
              <Node Id="8" Class="entity:TagPoint" EntityGUID_64="cd"/>
              <Node Id="9" Class="entity:ProximityTrigger" EntityGUID_64="ef"/>
              <Node Id="10" Class="BRB:PlayerRoad"><Inputs road_Road="test road"/></Node>
            </Nodes><Edges>
              <Edge enabled="1" nodeOut="1" portOut="Enter" nodeIn="3" portIn="in1"/>
              <Edge enabled="1" nodeOut="2" portOut="onEvent" nodeIn="3" portIn="in2"/>
              <Edge enabled="1" nodeOut="3" portOut="Out" nodeIn="4" portIn="Play"/>
              <Edge enabled="1" nodeOut="4" portOut="Done" nodeIn="5" portIn="Start_Music"/>
              <Edge enabled="1" nodeOut="4" portOut="Done" nodeIn="6" portIn="update"/>
              <Edge enabled="1" nodeOut="6" portOut="Sonic" nodeIn="7" portIn="Beam"/>
              <Edge enabled="1" nodeOut="8" portOut="pos" nodeIn="7" portIn="Position"/>
              <Edge enabled="1" nodeOut="9" portOut="Enter" nodeIn="10" portIn="Enable"/>
            </Edges></FlowGraph>
          </Entity>
        </Objects></Mission>
        """;

    [TestMethod]
    public void ReadyAndSpawnTriggerSelectMovieAndItsDestinationRoad()
    {
        const float WORLD_X = 13, WORLD_Y = 12, WORLD_Z = 0;
        using var mission = _Stream(MISSION);
        var opening = CryOpeningImporter.Read(mission);
        Assert.AreEqual(MOVIE, opening.Movie);
        Assert.AreEqual(MUSIC, opening.Music);
        Assert.AreEqual(new Vector3(WORLD_X, WORLD_Y, WORLD_Z), opening.Destination);
        Assert.AreEqual(ROAD, opening.Road);
    }

    [TestMethod]
    [DataRow("<FlowGraph enabled=\"1\">", "<FlowGraph enabled=\"0\">")]
    [DataRow("enabled=\"1\" nodeOut=\"2\"", "enabled=\"0\" nodeOut=\"2\"")]
    [DataRow("EntityId=\"1\" Pos=\"10,0,0\"", "EntityId=\"1\" Pos=\"20,0,0\"")]
    [DataRow("portOut=\"Done\" nodeIn=\"6\"", "portOut=\"Play\" nodeIn=\"6\"")]
    [DataRow("Pos=\"0,6,0\"", "Pos=\"0,12,0\"")]
    [DataRow("EntityId=\"4\" Pos=", "EntityId=\"4\" ParentId=\"5\" Pos=")]
    [DataRow("nodeIn=\"10\"", "nodeIn=\"404\"")]
    [DataRow("EntityClass=\"Parent\"", "EntityClass=\"SpawnPoint\"")]
    [DataRow("Id=\"10\" Class=", "Id=\"9\" Class=")]
    [DataRow("EntityGuid=\"CD\"", "EntityGuid=\"ab\"")]
    public void DisabledUnreachableOrBrokenOpeningCannotStartAChase(string source, string replacement)
    {
        using var mission = _Stream(MISSION.Replace(source, replacement, StringComparison.Ordinal));
        Assert.ThrowsExactly<InvalidDataException>(() => CryOpeningImporter.Read(mission));
    }

    private static MemoryStream _Stream(string value) => new(Encoding.UTF8.GetBytes(value));
}
