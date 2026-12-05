using System.Numerics;
using System.Text;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LevelExitChecks
{
    private const string HUB = "Hub01_ExcavationSite", ROAD = "Road_H1-R2", MOVIE = "L01-11", EXIT = "exit trigger", WALK = "walk trigger", NEAR = "near trigger", DIG_SITE = "Level04_LyricsDigSite", RETURN = "return";
    private const int TRIGGERED = 3, SAVEPOINT = 20, LEVEL_START = 0, MISSING = 21;
    private const float NEAR_X = 50f, FIRST = 1f, SECOND = 2f, THIRD = 3f, INSIDE = 4f, OUTSIDE = 6f, LIFT = 10f, TURNED = 1.5707964f, TOLERANCE = .0001f;
    private const string MISSION = """
        <Mission>
          <Entity EntityId="1" Name="exit trigger" EntityClass="AreaTrigger" EntityGuid="exit"/>
          <Entity EntityId="2" Name="exit box" EntityClass="AreaBox" Pos="0,0,0"><Area BoxMin="-5,-5,0" BoxMax="5,5,12"><Entities><Entity Id="1"/></Entities></Area></Entity>
          <Entity EntityId="3" Name="walk trigger" EntityClass="AreaTrigger" EntityGuid="walk"/>
          <Entity EntityId="4" Name="walk box" EntityClass="AreaBox" Pos="100,0,0"><Area BoxMin="-2,-15,0" BoxMax="2,15,60"><Entities><Entity Id="3"/></Entities></Area></Entity>
          <Entity EntityId="5" Name="story trigger" EntityClass="AreaTrigger" EntityGuid="story"/>
          <Entity EntityId="6" Name="return" EntityClass="brbCheckpoint" Pos="10,20,30" Rotate="0.70710677,0,0,-0.70710677">
            <Properties i__checkpoint_num="20" b__offset_localspace="0" vector_CheckpointOffset="0,0,10"/>
          </Entity>
          <Entity EntityId="9" Name="near trigger" EntityClass="ProximityTrigger" EntityGuid="near" Pos="50,0,0"><Properties DimX="4" DimY="4" DimZ="4"/></Entity>
          <Entity EntityId="8" Name="start" EntityClass="SpawnPoint" Pos="1,2,3"/>
          <Entity EntityId="7" EntityClass="Controller"><FlowGraph enabled="1"><Nodes>
            <Node Id="1" Class="entity:AreaTrigger" EntityGUID_64="exit"/>
            <Node Id="2" Class="Animations:PlayBinkFMV"><Inputs video="L01-11"/></Node>
            <Node Id="3" Class="BRB:Save:LaunchLevel"><Inputs LevelName="Hub01_ExcavationSite" SavepointNumber="20"/></Node>
            <Node Id="4" Class="entity:AreaTrigger" EntityGUID_64="walk"/>
            <Node Id="5" Class="BRB:Save:LaunchLevel"><Inputs LevelName="Road_H1-R2" SavepointNumber="0"/></Node>
            <Node Id="6" Class="Time:FrameDelay"/>
            <Node Id="7" Class="BRB:Save:LaunchLevel"><Inputs LevelName="Hub02_SeasideVillage" SavepointNumber="0"/></Node>
            <Node Id="8" Class="entity:ProximityTrigger" EntityGUID_64="near"/>
            <Node Id="9" Class="Time:Delay"/>
            <Node Id="10" Class="Image:ScreenFader"/>
            <Node Id="11" Class="BRB:Save:LaunchLevel"><Inputs LevelName="Level04_LyricsDigSite" SavepointNumber="0"/></Node>
          </Nodes><Edges>
            <Edge nodeIn="2" nodeOut="1" portIn="Play" portOut="Enter" enabled="1"/>
            <Edge nodeIn="3" nodeOut="2" portIn="Update" portOut="Done" enabled="1"/>
            <Edge nodeIn="5" nodeOut="4" portIn="Update" portOut="Enter" enabled="1"/>
            <Edge nodeIn="7" nodeOut="6" portIn="Update" portOut="out" enabled="1"/>
            <Edge nodeIn="9" nodeOut="8" portIn="in" portOut="Enter" enabled="1"/>
            <Edge nodeIn="10" nodeOut="9" portIn="FadeOut" portOut="out" enabled="1"/>
            <Edge nodeIn="11" nodeOut="10" portIn="Update" portOut="FadedOut" enabled="1"/>
          </Edges></FlowGraph></Entity>
        </Mission>
        """;

    [TestMethod]
    public void TriggeredLaunchesBecomeExitsAndScriptedOnesAreLeftOut()
    {
        using var mission = _Mission();
        var exits = CryLevelExitImporter.Read(mission);

        Assert.HasCount(TRIGGERED, exits);
        var (film, walk) = (exits.Single(exit => exit.Trigger == EXIT), exits.Single(exit => exit.Trigger == WALK));
        Assert.AreEqual((HUB, SAVEPOINT, MOVIE), (film.Level, film.Savepoint, film.Movie));
        Assert.AreEqual((ROAD, LEVEL_START, (string?)null), (walk.Level, walk.Savepoint, walk.Movie));
        Assert.IsTrue(film.Reached(new(INSIDE, INSIDE, INSIDE)));
        Assert.IsFalse(film.Reached(new(OUTSIDE, INSIDE, INSIDE)));
        var near = exits.Single(exit => exit.Trigger == NEAR);
        Assert.AreEqual(DIG_SITE, near.Level);
        Assert.IsTrue(near.Reached(new(NEAR_X, LEVEL_START, LEVEL_START)));
    }

    [TestMethod]
    public void ArrivalsStandAtTheNumberedCheckpointPlusItsOffset()
    {
        using var first = _Mission();
        var arrival = CryLevelExitImporter.Arrival(first, SAVEPOINT);
        using var second = _Mission();

        Assert.IsNotNull(arrival);
        Assert.AreEqual(RETURN, arrival.Value.Name);
        Assert.AreEqual(new Vector3(LIFT, LIFT + LIFT, LIFT + LIFT + LIFT + LIFT), arrival.Value.Spawn);
        Assert.AreEqual(TURNED, MathF.Abs(arrival.Value.Heading), TOLERANCE);
        Assert.IsNull(CryLevelExitImporter.Arrival(second, MISSING));
    }

    [TestMethod]
    public void TheSpawnPointIsTheArrivalForTheLevelStart()
    {
        using var mission = _Mission();
        var arrivals = CryLevelExitImporter.Arrivals(mission);

        CollectionAssert.AreEqual(new[] { LEVEL_START, SAVEPOINT }, arrivals.Select(arrival => arrival.Savepoint).ToArray());
        Assert.AreEqual(new Vector3(FIRST, SECOND, THIRD), arrivals[LEVEL_START].Spawn);
    }

    [TestMethod]
    public void AMissingSavePointMeansTheLevelStartButAMalformedOneIsAnError()
    {
        const string WALK_LAUNCH = "LevelName=\"Road_H1-R2\" SavepointNumber=\"0\"", ABSENT = "LevelName=\"Road_H1-R2\"";
        const string MALFORMED = "LevelName=\"Road_H1-R2\" SavepointNumber=\"oops\"", OVERFLOW = "LevelName=\"Road_H1-R2\" SavepointNumber=\"99999999999\"";
        using var absent = _Mission(MISSION.Replace(WALK_LAUNCH, ABSENT, StringComparison.Ordinal));
        Assert.AreEqual(LEVEL_START, CryLevelExitImporter.Read(absent).Single(exit => exit.Trigger == WALK).Savepoint);

        using var malformed = _Mission(MISSION.Replace(WALK_LAUNCH, MALFORMED, StringComparison.Ordinal));
        Assert.Throws<InvalidDataException>(() => CryLevelExitImporter.Read(malformed));
        using var overflow = _Mission(MISSION.Replace(WALK_LAUNCH, OVERFLOW, StringComparison.Ordinal));
        Assert.Throws<InvalidDataException>(() => CryLevelExitImporter.Read(overflow));
    }

    private static MemoryStream _Mission(string text) => new(Encoding.UTF8.GetBytes(text));

    private static MemoryStream _Mission() => new(Encoding.UTF8.GetBytes(MISSION));
}
