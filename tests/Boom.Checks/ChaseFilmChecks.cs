using System.Numerics;
using System.Text;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseFilmChecks
{
    private const string FIRST = "part one", SECOND = "part two", MUSIC = "next cue";
    private const int START = 0, TICK = 20, DELAY = 3;
    private const float OUTSIDE = 4, BEAM = 2;
    private const string MISSION = """
        <Mission>
          <Entity EntityId="1" EntityClass="ProximityTrigger" EntityGuid="trigger"><Properties DimX="2" DimY="2" DimZ="2"/></Entity>
          <Entity EntityId="3" EntityClass="TagPoint" EntityGuid="arena" Pos="0,4,0"/>
          <Entity EntityId="4" ParentId="3" EntityClass="brbAcceleratorPad" EntityGuid="boost" Pos="0,-2,0"/>
          <Entity EntityId="2" EntityClass="Controller"><FlowGraph enabled="1"><Nodes>
            <Node Id="1" Class="entity:ProximityTrigger" EntityGUID_64="trigger"/>
            <Node Id="2" Class="Logic:Once"/>
            <Node Id="3" Class="Animations:PlayBinkFMV"><Inputs video="part one"/></Node>
            <Node Id="4" Class="Time:FrameDelay"><Inputs delay="0.05"/></Node>
            <Node Id="5" Class="Logic:Any"/>
            <Node Id="6" Class="Animations:PlayBinkFMV"><Inputs video="part two"/></Node>
            <Node Id="7" Class="Music:BrbMusicCue"><Inputs CueName="next cue"/></Node>
            <Node Id="8" Class="Image:ScreenFader"><Inputs FadeOutTime="0"/></Node>
            <Node Id="9" Class="BRB:SelectCharacters"><Inputs Sonic="0" Tails="1"/></Node>
            <Node Id="10" Class="BRB:GetBRBPlayer"/>
            <Node Id="11" Class="BRB:BeamPlayer"/>
            <Node Id="12" Class="entity:TagPoint" EntityGUID_64="arena"/>
            <Node Id="13" Class="Logic:Any"/>
            <Node Id="14" Class="BRB:SelectCharacters"><Inputs Sonic="0" Tails="1"/></Node>
            <Node Id="15" Class="Entity:GetPos" EntityGUID_64="boost"/>
            <Node Id="16" Class="BRB:BeamPlayer"/>
          </Nodes><Edges>
            <Edge enabled="1" nodeOut="1" portOut="Enter" nodeIn="2" portIn="Input1"/>
            <Edge enabled="1" nodeOut="2" portOut="Out" nodeIn="3" portIn="Play"/>
            <Edge enabled="1" nodeOut="1" portOut="Enter" nodeIn="4" portIn="in"/>
            <Edge enabled="1" nodeOut="4" portOut="out" nodeIn="5" portIn="in1"/>
            <Edge enabled="1" nodeOut="5" portOut="out" nodeIn="6" portIn="Play"/>
            <Edge enabled="1" nodeOut="6" portOut="Done" nodeIn="7" portIn="Start_Music"/>
            <Edge enabled="1" nodeOut="5" portOut="out" nodeIn="8" portIn="FadeOut"/>
            <Edge enabled="1" nodeOut="8" portOut="FadedOut" nodeIn="9" portIn="Update"/>
            <Edge enabled="1" nodeOut="9" portOut="Done" nodeIn="10" portIn="update"/>
            <Edge enabled="1" nodeOut="10" portOut="Sonic" nodeIn="11" portIn="Beam"/>
            <Edge enabled="1" nodeOut="12" portOut="pos" nodeIn="11" portIn="Position"/>
            <Edge enabled="1" nodeOut="3" portOut="Done" nodeIn="13" portIn="in2"/>
            <Edge enabled="1" nodeOut="13" portOut="out" nodeIn="14" portIn="Update"/>
            <Edge enabled="1" nodeOut="14" portOut="Done" nodeIn="15" portIn="Get"/>
            <Edge enabled="1" nodeOut="15" portOut="Pos" nodeIn="16" portIn="Position"/>
          </Edges></FlowGraph></Entity>
        </Mission>
        """;

    [TestMethod]
    public void MoviesStartOnEntryAndRetainTheAuthoredDelayAndMusic()
    {
        var outside = Vector3.UnitY * OUTSIDE;
        using var source = _Mission(MISSION);
        var first = CryChaseFilmImporter.Read(source, FIRST);
        Assert.AreEqual(TICK, first.Enter(outside, Vector3.Zero, TICK));
        Assert.IsNull(first.Enter(Vector3.Zero, Vector3.Zero, TICK));
        Assert.IsNull(first.Enter(Vector3.Zero, outside, TICK));
        Assert.IsNull(first.Music);
        Assert.IsNull(first.Arrival);
        Assert.AreEqual(Vector3.UnitY * BEAM, first.Resume);
        source.Position = START;
        var second = CryChaseFilmImporter.Read(source, SECOND);
        using var saved = new MemoryStream();
        second.Write(saved);
        saved.Position = START;
        var loaded = ChaseFilmCue.Read(saved);
        Assert.AreEqual(SECOND, loaded.Movie);
        Assert.AreEqual(MUSIC, loaded.Music);
        const string LEAD = "Sonic";
        const int ONE_TICK = 1;
        Assert.AreEqual(new ChaseArrival(LEAD, Vector3.UnitY * OUTSIDE, START, ONE_TICK), loaded.Arrival);
        Assert.AreEqual(TICK + DELAY, loaded.Enter(outside, Vector3.Zero, TICK));
        Assert.IsNull(loaded.Resume);
    }

    [TestMethod]
    [DataRow("portIn=\"Input1\"", "portIn=\"Reset\"")]
    [DataRow("portIn=\"Input1\"", "portIn=\"Inactive\"")]
    [DataRow("enabled=\"1\" nodeOut=\"2\"", "enabled=\"0\" nodeOut=\"2\"")]
    [DataRow("EntityGUID_64=\"trigger\"", "EntityGUID_64=\"other\"")]
    public void ResetSignalsAndDisconnectedGatesCannotQueueAMovie(string find, string replacement)
    {
        using var stream = _Mission(MISSION.Replace(find, replacement, StringComparison.Ordinal));
        Assert.ThrowsExactly<InvalidDataException>(() => CryChaseFilmImporter.Read(stream, FIRST));
    }

    [TestMethod]
    [DataRow("Sonic=\"0\"", "Sonic=\"1\"")]
    [DataRow("EntityGUID_64=\"arena\"", "EntityGUID_64=\"absent\"")]
    public void BrokenArenaHandoffCannotTargetTheWrongPlayer(string find, string replacement)
    {
        using var stream = _Mission(MISSION.Replace(find, replacement, StringComparison.Ordinal));
        Assert.ThrowsExactly<InvalidDataException>(() => CryChaseFilmImporter.Read(stream, SECOND));
    }

    [TestMethod]
    public void ABeamAfterTheMovieNeedsOneTargetThatExists()
    {
        const string BEAM_EDGE = "<Edge enabled=\"1\" nodeOut=\"15\" portOut=\"Pos\" nodeIn=\"16\" portIn=\"Position\"/>";
        const string SECOND_BEAM = BEAM_EDGE + "<Edge enabled=\"1\" nodeOut=\"14\" portOut=\"Done\" nodeIn=\"12\" portIn=\"Get\"/>"
            + "<Edge enabled=\"1\" nodeOut=\"12\" portOut=\"Pos\" nodeIn=\"16\" portIn=\"Position\"/>";
        const string ARENA_NODE = "Class=\"entity:TagPoint\" EntityGUID_64=\"arena\"", ARENA_AS_SOURCE = "Class=\"Entity:GetPos\" EntityGUID_64=\"arena\"";
        const string BOOST_SOURCE = "EntityGUID_64=\"boost\"", ABSENT_SOURCE = "EntityGUID_64=\"absent\"";
        using var missing = _Mission(MISSION.Replace(BOOST_SOURCE, ABSENT_SOURCE, StringComparison.Ordinal));
        Assert.ThrowsExactly<InvalidDataException>(() => CryChaseFilmImporter.Read(missing, FIRST));
        using var twice = _Mission(MISSION.Replace(BEAM_EDGE, SECOND_BEAM, StringComparison.Ordinal).Replace(ARENA_NODE, ARENA_AS_SOURCE, StringComparison.Ordinal));
        Assert.ThrowsExactly<InvalidDataException>(() => CryChaseFilmImporter.Read(twice, FIRST));
        using var unused = _Mission(MISSION.Replace(BEAM_EDGE, string.Empty, StringComparison.Ordinal));
        Assert.IsNull(CryChaseFilmImporter.Read(unused, FIRST).Resume);
    }

    private static MemoryStream _Mission(string mission) => new(Encoding.UTF8.GetBytes(mission));
}
