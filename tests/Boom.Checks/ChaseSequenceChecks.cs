using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseSequenceChecks
{
    private const string SEQUENCES = "\"sequences\"";
    private const string NAME = "S01_3A", TILE = "tile", OTHER = "S01_9Z", INTRO = "intro";
    private const float RISE = 2, END = 1, HALF = .5f, GATE_AT = 2.5f, GATE = .5f, TOLERANCE = .0001f, LATER = 2;
    private const int FIRST = 0, ENOUGH = 120, KEYS = 2, LAST = 1;
    private const string MISSION = """
        <Mission>
          <Entity Name="gate" EntityId="1" EntityClass="ProximityTrigger" EntityGuid="gate" Pos="0,2.5,0"><Properties DimX="1" DimY="1" DimZ="1"/></Entity>
          <Entity Name="road" EntityId="2" EntityClass="Brush" EntityGuid="road" Pos="10,0,0" Rotate="0,0,0,1"/>
          <Entity Name="tile" EntityId="3" EntityClass="Destroyable" EntityGuid="tile" ParentId="2" Pos="1,0,0"/>
          <Entity Name="still" EntityId="4" EntityClass="Destroyable" EntityGuid="still" Pos="0,0,0"/>
          <Entity EntityId="5" EntityClass="Controller"><FlowGraph enabled="1"><Nodes>
            <Node Id="1" Class="entity:ProximityTrigger" EntityGUID_64="gate"/>
            <Node Id="2" Class="Logic:Once"/>
            <Node Id="3" Class="Animations:PlaySequence"><Inputs seq_Sequence_File="S01_3A"/></Node>
            <Node Id="4" Class="Logic:Once"/>
            <Node Id="5" Class="Animations:PlaySequence"><Inputs seq_Sequence_File="S01_3A"/></Node>
            <Node Id="6" Class="Game:Start"/>
          </Nodes><Edges>
            <Edge enabled="1" nodeOut="1" portOut="Enter" nodeIn="2" portIn="Input1"/>
            <Edge enabled="1" nodeOut="2" portOut="Out" nodeIn="3" portIn="Trigger"/>
            <Edge enabled="1" nodeOut="6" portOut="output" nodeIn="4" portIn="Input1"/>
            <Edge enabled="1" nodeOut="4" portOut="Out" nodeIn="5" portIn="Trigger"/>
          </Edges></FlowGraph></Entity>
        </Mission>
        """;
    private const string MOVIES = """
        <SequenceData><Sequence Name="S01_3A"><Nodes>
          <Node EntityGUID="tile"><Track ParamId="1">
            <NewSubTrack><Key value="0,1"/><Key value="1,3"/></NewSubTrack><NewSubTrack/><NewSubTrack/></Track></Node>
          <Node EntityGUID="still"><Track ParamId="1"><NewSubTrack/><NewSubTrack/><NewSubTrack/></Track></Node>
          <Node EntityGUID="gone"><Track ParamId="1">
            <NewSubTrack><Key value="0,1"/></NewSubTrack><NewSubTrack/><NewSubTrack/></Track></Node>
        </Nodes></Sequence></SequenceData>
        """;

    [TestMethod]
    public void ATrackInterpolatesBetweenKeysAndHoldsBothEnds()
    {
        var track = _Track();
        Assert.AreEqual(Vector3.Zero, track.Offset(-END));
        Assert.AreEqual(Vector3.UnitZ * RISE * HALF, track.Offset(END * HALF));
        Assert.AreEqual(Vector3.UnitZ * RISE, track.Offset(END + LATER));
        Assert.IsFalse((track with { Keys = [.. track.Keys.Reverse()] }).Valid);
        Assert.IsFalse(new ChaseSequence(NAME, _Gate(), [track, track]).Valid);
    }

    [TestMethod]
    public void EnteringTheGateStartsTheSequenceOnceAndTheTickSurvivesASave()
    {
        var stage = ChaseStoryChecks.Stage() with { Sequences = [new(NAME, _Gate(), [_Track()])] };
        var story = stage.Begin();
        Assert.IsTrue(story.FinishMovie(INTRO));
        Assert.IsFalse(JsonSerializer.Serialize(story.State).Contains(SEQUENCES, StringComparison.OrdinalIgnoreCase));
        Array.ForEach(Enumerable.Range(FIRST, ENOUGH).ToArray(), _ =>
        {
            story.Step(default);
            if (story.State.Movie is {} movie)
                story.FinishMovie(movie);
        });
        var started = story.State.Sequences!.Single();
        Assert.AreEqual(NAME, started.Key);
        Assert.IsTrue(started.Value > FIRST);

        var saved = JsonSerializer.Deserialize<ChaseStoryState>(JsonSerializer.Serialize(story.State))!;
        Assert.AreEqual(started, saved.Sequences!.Single());
        var restored = stage.Begin(saved);
        restored.Step(default);
        story.Step(default);
        Assert.AreEqual(started, restored.State.Sequences!.Single());
        Assert.ThrowsExactly<InvalidDataException>(() => ChaseStoryChecks.Stage().Begin(saved));
        Assert.ThrowsExactly<InvalidDataException>(() => stage.Begin(saved with
        {
            Sequences = ImmutableSortedDictionary.CreateRange(StringComparer.Ordinal, [KeyValuePair.Create(OTHER, FIRST)]),
        }));
    }

    [TestMethod]
    public void TheCookedStageKeepsItsSequencesAndOlderStagesLoadWithout()
    {
        var sequence = new ChaseSequence(NAME, _Gate(), [_Track()]);
        var stage = ChaseStoryChecks.Stage() with { Sequences = [sequence] };
        using var file = new MemoryStream();
        stage.Write(file);
        file.Position = FIRST;
        var read = OpeningStage.Read(file).Sequences.Single();
        Assert.AreEqual(NAME, read.Name);
        Assert.IsTrue(read.Tracks.Single().Keys.SequenceEqual(sequence.Tracks.Single().Keys));
        Assert.AreEqual(sequence.Trigger.Position, read.Trigger.Position);
        using var older = new MemoryStream();
        ChaseStoryChecks.Stage().Write(older);
        older.Position = FIRST;
        Assert.IsTrue(OpeningStage.Read(older).Sequences.IsEmpty);
    }

    [TestMethod]
    public void TheImporterReadsTheGateAndWorldOffsetsOfKnownEntities()
    {
        using var mission = new MemoryStream(Encoding.UTF8.GetBytes(MISSION));
        using var movies = new MemoryStream(Encoding.UTF8.GetBytes(MOVIES));
        var sequence = CryChaseSequenceImporter.Read(mission, movies, NAME);
        Assert.IsTrue(sequence.Valid);
        Assert.IsTrue(sequence.Trigger.Contains(Vector3.UnitY * GATE_AT));
        var track = sequence.Tracks.Single();
        Assert.AreEqual(TILE, track.Entity);
        Assert.AreEqual(KEYS, track.Keys.Length);
        Assert.AreEqual(Vector3.Zero, track.Keys[FIRST].Offset);
        Assert.AreEqual(END, track.Keys[^LAST].Seconds);
        Assert.AreEqual(-RISE, track.Keys[^LAST].Offset.X, TOLERANCE);
        Assert.AreEqual(FIRST, track.Keys[^LAST].Offset.Y, TOLERANCE);

        mission.Position = FIRST;
        movies.Position = FIRST;
        Assert.ThrowsExactly<InvalidDataException>(() => CryChaseSequenceImporter.Read(mission, movies, OTHER));
    }

    private static ChaseSequenceTrack _Track() =>
        new(TILE, [new(FIRST, Vector3.Zero), new(END, Vector3.UnitZ * RISE)]);

    private static ChaseTrigger _Gate() => new(Vector3.UnitY * GATE_AT, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ,
        -Vector3.One * GATE, Vector3.One * GATE);
}
