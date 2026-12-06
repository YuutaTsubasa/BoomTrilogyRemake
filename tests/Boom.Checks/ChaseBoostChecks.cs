using System.Numerics;
using System.Text;
using System.Text.Json;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseBoostChecks
{
    private const string ROAD = "boost road", PAD = "pad", ASIDE = "aside", LAYER = "S01_Design";
    private const float RUN = 128, WIDTH = 2, BASE = 23, BOOST = 60, HOLD = .5f, ACCELERATION = 100, PAD_AT = 4, FAR = 10, NEAR = 2;
    private const float TOLERANCE = .001f, NONE = 0, HEIGHT = 3;
    private const int FIRST = 0, SECOND = 1, SECONDS = 2;
    private const string MISSION = """
        <Mission>
          <Entity Name="pad" EntityId="1" EntityClass="brbAcceleratorPad" Layer="S01_Design" Pos="1,2,3">
            <Properties boostSpeed="60" boostTime="0.67" acceleration="100" bActive="1"/></Entity>
          <Entity Name="other layer" EntityId="2" EntityClass="brbAcceleratorPad" Layer="S12_Design" Pos="0,0,0">
            <Properties boostSpeed="80" boostTime="1" acceleration="100" bActive="1"/></Entity>
          <Entity Name="inactive" EntityId="3" EntityClass="brbAcceleratorPad" Layer="S01_Design" Pos="0,0,0">
            <Properties boostSpeed="80" boostTime="1" acceleration="100" bActive="0"/></Entity>
          <Entity Name="ring" EntityId="4" EntityClass="brbRing" Layer="S01_Design" Pos="0,0,0"/>
        </Mission>
        """;

    [TestMethod]
    public void CrossingAPadEasesToItsSpeedHoldsItAndEasesBackToTheRunSpeed()
    {
        var pad = new ChaseBoostPad(PAD, Vector3.UnitY * PAD_AT, BOOST, HOLD, ACCELERATION);
        var offRoad = pad with { Name = ASIDE, Position = new(FAR, NEAR, NONE) };
        var chase = new RoadChase(_Road(), null, [pad, offRoad]);
        var speeds = Enumerable.Range(FIRST, SECONDS * RoadChase.HERTZ).Select(_ =>
        {
            chase.Step(default);
            return RoadChase.SpeedOf(chase.State);
        }).ToArray();
        Assert.AreEqual(BASE, speeds[FIRST], TOLERANCE);
        Assert.AreEqual(BASE, speeds[SECOND], TOLERANCE);
        Assert.AreEqual(BOOST, speeds.Max(), TOLERANCE);
        Assert.AreEqual(BASE, speeds.Last(), TOLERANCE);
        Assert.IsNull(chase.State.Boost);
        var rising = Array.FindIndex(speeds, speed => speed > BASE);
        Assert.AreEqual(BASE + ACCELERATION / RoadChase.HERTZ, speeds[rising], TOLERANCE);
    }

    [TestMethod]
    public void ABoostInProgressSurvivesASaveAndBadPadsAreRejected()
    {
        var pad = new ChaseBoostPad(PAD, Vector3.UnitY * PAD_AT, BOOST, HOLD, ACCELERATION);
        var road = _Road();
        var chase = new RoadChase(road, null, [pad]);
        const int PAST_THE_PAD = 12;
        Array.ForEach(Enumerable.Range(FIRST, PAST_THE_PAD).ToArray(), _ => chase.Step(default));
        Assert.IsNotNull(chase.State.Boost);

        var saved = JsonSerializer.Deserialize<ChaseRide>(JsonSerializer.Serialize(chase.State));
        Assert.AreEqual(chase.State, saved);
        var restored = new RoadChase(road, saved, [pad]);
        chase.Step(default);
        restored.Step(default);
        Assert.AreEqual(chase.State, restored.State);
        Assert.ThrowsExactly<InvalidDataException>(() => new RoadChase(road, null, [pad with { Speed = NONE }]));
        Assert.ThrowsExactly<InvalidDataException>(() => new RoadChase(road, null, [pad with { Seconds = float.NaN }]));
        Assert.ThrowsExactly<ArgumentException>(() => new RoadChase(road, saved with { Boost = saved.Boost!.Value with { Acceleration = NONE } }));
    }

    [TestMethod]
    public void TheCookedStageKeepsItsPadsAndOlderStagesLoadWithout()
    {
        var pad = new ChaseBoostPad(PAD, Vector3.UnitY * PAD_AT, BOOST, HOLD, ACCELERATION);
        var stage = ChaseStoryChecks.Stage() with { BoostPads = [pad] };
        using var file = new MemoryStream();
        stage.Write(file);
        file.Position = FIRST;
        Assert.AreEqual(pad, OpeningStage.Read(file).BoostPads.Single());
        using var older = new MemoryStream();
        ChaseStoryChecks.Stage().Write(older);
        older.Position = FIRST;
        Assert.IsTrue(OpeningStage.Read(older).BoostPads.IsEmpty);
    }

    [TestMethod]
    public void TheImporterReadsActivePadsOnTheRequestedLayer()
    {
        const float SECONDS_ON_PAD = .67f;
        using var mission = new MemoryStream(Encoding.UTF8.GetBytes(MISSION));
        var pad = CryBoostPadImporter.Read(mission, LAYER).Single();
        Assert.AreEqual(new ChaseBoostPad(PAD, new(SECOND, SECONDS, HEIGHT), BOOST, SECONDS_ON_PAD, ACCELERATION), pad);
        const string TIME = "boostTime=\"0.67\" ";
        using var broken = new MemoryStream(Encoding.UTF8.GetBytes(MISSION.Replace(TIME, string.Empty, StringComparison.Ordinal)));
        Assert.ThrowsExactly<InvalidDataException>(() => CryBoostPadImporter.Read(broken, LAYER));
    }

    private static RoadDefinition _Road()
    {
        var end = Vector3.UnitY * RUN;
        return new(ROAD, WIDTH, [new(Vector3.Zero, Vector3.Zero, Vector3.Zero, NONE), new(end, end, end, NONE)]);
    }
}
