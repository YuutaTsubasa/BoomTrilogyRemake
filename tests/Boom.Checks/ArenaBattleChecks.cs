using System.Text;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ArenaBattleChecks
{
    private const int ZERO = 0, FIRST = 1, INITIAL = 12, SPACING = 6, MOVIE_DELAY = 2, MEMBERS = 2;
    private const string MOVIE = "last film", END = "victory", MUSIC = "new cue", NODES_END = "</Nodes>", EDGES_END = "</Edges>", MISSION_END = "</Mission>";
    private const string NODES = """
        <Node Id="7" Class="Logic:All"/><Node Id="8" Class="entity:BrbSpawnController" EntityGUID_64="more"/>
        <Node Id="9" Class="entity:BrbSpawnController" EntityGUID_64="coop"/><Node Id="10" Class="Logic:All"/>
        <Node Id="11" Class="Time:Delay"><Inputs delay="0.03"/></Node>
        <Node Id="12" Class="Animations:PlayBinkFMV"><Inputs video="victory"/></Node>
        <Node Id="13" Class="Music:BrbMusicCue"><Inputs CueName="new cue"/></Node>
        </Nodes>
        """;
    private const string EDGES = """
        <Edge enabled="1" nodeOut="6" portOut="Done" nodeIn="7" portIn="in1"/>
        <Edge enabled="1" nodeOut="7" portOut="Out" nodeIn="8" portIn="Activate"/>
        <Edge enabled="1" nodeOut="8" portOut="Done" nodeIn="9" portIn="Activate"/>
        <Edge enabled="1" nodeOut="8" portOut="Done" nodeIn="10" portIn="in1"/>
        <Edge enabled="1" nodeOut="9" portOut="Done" nodeIn="10" portIn="in2"/>
        <Edge enabled="1" nodeOut="10" portOut="Out" nodeIn="11" portIn="in"/>
        <Edge enabled="1" nodeOut="11" portOut="out" nodeIn="12" portIn="Play"/>
        <Edge enabled="1" nodeOut="12" portOut="Done" nodeIn="13" portIn="Start_Music"/>
        </Edges>
        """;
    private const string CONTROLLERS = """
        <Entity EntityId="5" EntityClass="BrbSpawnController" EntityGuid="more"><EntityLinks><Link TargetId="2"/></EntityLinks></Entity>
        <Entity EntityId="6" EntityClass="BrbSpawnController" EntityGuid="coop"><Properties b_MultiplayerOnly="1"/></Entity>
        </Mission>
        """;
    internal static string Scene => ArenaSpawnChecks.SCENE.Replace(NODES_END, NODES).Replace(EDGES_END, EDGES).Replace(MISSION_END, CONTROLLERS);

    [TestMethod]
    public void FinalKillsActivateReinforcementsAndStartTheMovieTimer()
    {
        using var mission = new MemoryStream(Encoding.UTF8.GetBytes(Scene));
        var source = CryBattleImporter.Read(mission, MOVIE);
        using var data = new MemoryStream();
        source.Write(data);
        data.Position = ZERO;
        var plan = ArenaBattlePlan.Read(data);
        Assert.AreEqual(MOVIE_DELAY, plan.MovieDelay);
        var battle = new ArenaBattle(plan);
        Array.ForEach(Enumerable.Range(FIRST, INITIAL - FIRST).ToArray(), _ => battle.Step([]));
        var initial = battle.Step([]).Spawned;
        Assert.HasCount(MEMBERS, initial);
        Assert.ThrowsExactly<InvalidDataException>(() => battle.Step([initial[FIRST].Id]));
        Assert.AreEqual(INITIAL, battle.Tick);
        Assert.IsEmpty(battle.Step([initial[ZERO].Id]).Spawned);
        Assert.ThrowsExactly<InvalidDataException>(() => battle.Step([initial[ZERO].Id]));
        Array.ForEach(Enumerable.Range(FIRST, SPACING - FIRST).ToArray(), _ => battle.Step([]));
        var more = battle.Step([initial[FIRST].Id]).Spawned;
        Assert.HasCount(MEMBERS, more);
        Assert.IsNull(battle.Step(more.Select(spawn => spawn.Id)).Movie);
        Assert.IsNull(battle.Step([]).Movie);
        Assert.AreEqual(END, battle.Step([]).Movie);
        Assert.IsNull(battle.Step([]).Movie);
        Assert.ThrowsExactly<InvalidOperationException>(() => battle.FinishMovie(MOVIE));
        battle.FinishMovie(END);
        Assert.AreEqual(MUSIC, battle.Music);
    }

    [TestMethod]
    [DataRow("b_MultiplayerOnly=\"1\"", "b_MultiplayerOnly=\"0\"")]
    [DataRow("nodeIn=\"10\" portIn=\"in2\"", "nodeIn=\"10\" portIn=\"in1\"")]
    [DataRow("nodeIn=\"7\" portIn=\"in1\"", "nodeIn=\"7\" portIn=\"Reset\"")]
    [DataRow("portIn=\"Start_Music\"", "portIn=\"Stop_Music\"")]
    public void BrokenOrUnsupportedHandoffsFailImport(string before, string after)
    {
        using var mission = new MemoryStream(Encoding.UTF8.GetBytes(Scene.Replace(before, after)));
        Assert.ThrowsExactly<InvalidDataException>(() => CryBattleImporter.Read(mission, MOVIE));
    }
}
