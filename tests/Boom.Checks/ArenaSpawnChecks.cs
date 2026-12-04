using System.Numerics;
using System.Text;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ArenaSpawnChecks
{
    private const string MOVIE = "last film", KIND = "test-enemy";
    private const int ZERO = 0, ONE = 1, TWO = 2, CONTROLLER = 3, POINT = 2, ACTIVATION = 12, SPACING = 6;
    private const float WORLD_X = 10, WORLD_Y = 4;
    internal const string SCENE = """
        <Mission>
          <Entity EntityId="1" EntityClass="Parent" Pos="10,0,0" Scale="2,2,2"/>
          <Entity EntityId="2" EntityClass="BrbSpawnPoint" ParentId="1" Pos="0,2,0">
            <Properties es_EnemyType="test-enemy" i_SpawnWave="1" i_SpawnCount="2"/>
          </Entity>
          <Entity EntityId="3" EntityClass="BrbSpawnController" EntityGuid="ctrl">
            <EntityLinks><Link TargetId="2"/></EntityLinks><Properties f_SpawnDelay="0.1"/>
          </Entity>
          <Entity EntityId="4" EntityClass="Script"><FlowGraph enabled="1"><Nodes>
            <Node Id="1" Class="Logic:Any"/>
            <Node Id="2" Class="Animations:PlayBinkFMV"><Inputs video="last film"/></Node>
            <Node Id="3" Class="Image:ScreenFader"/>
            <Node Id="4" Class="Time:Delay"><Inputs delay="0.2"/></Node>
            <Node Id="5" Class="Logic:Any"/>
            <Node Id="6" Class="entity:BrbSpawnController" EntityGUID_64="ctrl"/>
          </Nodes><Edges>
            <Edge enabled="1" nodeOut="1" portOut="out" nodeIn="2" portIn="Play"/>
            <Edge enabled="1" nodeOut="1" portOut="out" nodeIn="3" portIn="FadeOut"/>
            <Edge enabled="1" nodeOut="3" portOut="FadedOut" nodeIn="4" portIn="in"/>
            <Edge enabled="1" nodeOut="4" portOut="out" nodeIn="5" portIn="in1"/>
            <Edge enabled="1" nodeOut="5" portOut="out" nodeIn="6" portIn="Activate"/>
          </Edges></FlowGraph></Entity>
        </Mission>
        """;

    [TestMethod]
    public void LinkedSpawnPointsKeepWaveMemberIdsPlacementAndIndividualDelays()
    {
        using var mission = _Stream(SCENE);
        var plan = CryArenaImporter.Read(mission, MOVIE);
        using var cooked = new MemoryStream();
        plan.Write(cooked);
        cooked.Position = ZERO;
        var restored = ArenaSpawnPlan.Read(cooked);
        Assert.IsEmpty(restored.Activate(ACTIVATION - ONE));
        var roster = restored.Activate(ACTIVATION).ToArray();
        Assert.HasCount(TWO, roster);
        Assert.AreEqual(new ArenaEnemyId(CONTROLLER, POINT, ZERO), roster[ZERO].Id);
        Assert.AreEqual(new ArenaEnemyId(CONTROLLER, POINT, ONE), roster[ONE].Id);
        Assert.AreEqual(new Vector3(WORLD_X, WORLD_Y, ZERO), roster[ONE].Position);
        Assert.AreEqual(KIND, roster[ONE].Kind);
        Assert.AreEqual(ONE, roster[ONE].Wave);
        Assert.AreEqual(ZERO, roster[ZERO].DelayTicks);
        Assert.AreEqual(SPACING, roster[ONE].DelayTicks);
        Assert.IsEmpty(restored.Activate(ACTIVATION + ONE));
    }

    [TestMethod]
    [DataRow("portIn=\"Activate\"", "portIn=\"Deactivate\"")]
    [DataRow("portOut=\"FadedOut\"", "portOut=\"FadedIn\"")]
    [DataRow("f_SpawnDelay=", "b_MultiplayerOnly=\"1\" f_SpawnDelay=")]
    [DataRow("TargetId=\"2\"", "TargetId=\"404\"")]
    [DataRow("i_SpawnCount=\"2\"", "i_SpawnCount=\"-1\"")]
    public void DisconnectedDisabledOrBrokenActivationCannotProduceAFight(string from, string to)
    {
        using var mission = _Stream(SCENE.Replace(from, to, StringComparison.Ordinal));
        Assert.ThrowsExactly<InvalidDataException>(() => CryArenaImporter.Read(mission, MOVIE));
    }

    private static MemoryStream _Stream(string xml) => new(Encoding.UTF8.GetBytes(xml));
}
