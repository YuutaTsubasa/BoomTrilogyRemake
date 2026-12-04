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
    private const float OUTSIDE = 4;
    private const string MISSION = """
        <Mission>
          <Entity EntityId="1" EntityClass="ProximityTrigger" EntityGuid="trigger"><Properties DimX="2" DimY="2" DimZ="2"/></Entity>
          <Entity EntityId="2" EntityClass="Controller"><FlowGraph enabled="1"><Nodes>
            <Node Id="1" Class="entity:ProximityTrigger" EntityGUID_64="trigger"/>
            <Node Id="2" Class="Logic:Once"/>
            <Node Id="3" Class="Animations:PlayBinkFMV"><Inputs video="part one"/></Node>
            <Node Id="4" Class="Time:FrameDelay"><Inputs delay="0.05"/></Node>
            <Node Id="5" Class="Logic:Any"/>
            <Node Id="6" Class="Animations:PlayBinkFMV"><Inputs video="part two"/></Node>
            <Node Id="7" Class="Music:BrbMusicCue"><Inputs CueName="next cue"/></Node>
          </Nodes><Edges>
            <Edge enabled="1" nodeOut="1" portOut="Enter" nodeIn="2" portIn="Input1"/>
            <Edge enabled="1" nodeOut="2" portOut="Out" nodeIn="3" portIn="Play"/>
            <Edge enabled="1" nodeOut="1" portOut="Enter" nodeIn="4" portIn="in"/>
            <Edge enabled="1" nodeOut="4" portOut="out" nodeIn="5" portIn="in1"/>
            <Edge enabled="1" nodeOut="5" portOut="out" nodeIn="6" portIn="Play"/>
            <Edge enabled="1" nodeOut="6" portOut="Done" nodeIn="7" portIn="Start_Music"/>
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
        source.Position = START;
        var second = CryChaseFilmImporter.Read(source, SECOND);
        using var saved = new MemoryStream();
        second.Write(saved);
        saved.Position = START;
        var loaded = ChaseFilmCue.Read(saved);
        Assert.AreEqual(SECOND, loaded.Movie);
        Assert.AreEqual(MUSIC, loaded.Music);
        Assert.AreEqual(TICK + DELAY, loaded.Enter(outside, Vector3.Zero, TICK));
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

    private static MemoryStream _Mission(string mission) => new(Encoding.UTF8.GetBytes(mission));
}
