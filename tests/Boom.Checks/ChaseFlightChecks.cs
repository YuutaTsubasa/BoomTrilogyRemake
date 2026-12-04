using System.Numerics;
using System.Text;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseFlightChecks
{
    private const string PAD = "test launch";
    private const string MISSION = """
        <Mission>
          <Entity EntityId="1" EntityClass="Parent" Pos="10,0,0" Scale="2,2,2"/>
          <Entity EntityId="2" EntityClass="brbJumpPadRoad" Name="test launch" ParentId="1" Pos="0,2,0"
                  Rotate="0.70710678,0,0,0.70710678">
            <Area BoxMin="-1,-0.25,-1" BoxMax="1,0.25,1"/>
            <Properties bActive="1" bForceTrajectory="1" bArchLaunch="1" bHitTarget="1" bAllowInterrupt="0" fSpeed="9" fLaunchDuration="1"/>
            <EntityLinks><Link TargetId="3"/></EntityLinks>
          </Entity>
          <Entity EntityId="3" EntityClass="TagPoint" ParentId="1" Pos="0,8,0"/>
        </Mission>
        """;
    private const float REST = 0, CENTER_X = 10, CENTER_Y = 4, TARGET_Y = 16, ONE = 1, HALF = .5f, GRAVITY = 25;
    private const float TOLERANCE = .0001f;
    private const int FIRST = 0, NEXT = 1, MIDDLE = RoadChase.HERTZ / 2;

    [TestMethod]
    public void CookedOrientedPadLaunchesAnArcAndLandsExactlyOnTheLinkedTarget()
    {
        using var mission = _Mission(MISSION);
        var authored = CryLaunchPadImporter.Read(mission, PAD);
        using var cooked = new MemoryStream();
        authored.Write(cooked);
        cooked.Position = FIRST;
        var pad = ChaseLaunchPad.Read(cooked);
        var start = new Vector3(CENTER_X, CENTER_Y + ONE, REST);
        Assert.IsNull(pad.Launch(start + Vector3.UnitX));
        var flight = pad.Launch(start)!;
        Assert.AreEqual(RoadChase.HERTZ, flight.Frames);
        Assert.AreEqual(start, flight.At(FIRST));
        var target = new Vector3(CENTER_X, TARGET_Y, REST);
        Assert.AreEqual(target, flight.At(flight.Frames));
        var middle = flight.At(MIDDLE);
        Assert.AreEqual((target.Y + start.Y) * HALF, middle.Y);
        Assert.AreEqual(GRAVITY * HALF * HALF * HALF, middle.Z, TOLERANCE);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => flight.At(-NEXT));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => flight.At(flight.Frames + NEXT));
    }

    [TestMethod]
    public void AutomaticDurationRoundsUpToAWholeSimulationTick()
    {
        const float METERS = 3.01f, SPEED = 3;
        var flight = new ChaseFlight(Vector3.Zero, Vector3.UnitX * METERS, SPEED, REST);
        Assert.AreEqual(RoadChase.HERTZ + NEXT, flight.Frames);
        Assert.AreEqual(Vector3.UnitX * METERS, flight.At(flight.Frames));
        var fromSave = new ChaseFlight(Vector3.Zero, Vector3.UnitX * METERS, SPEED, REST);
        Assert.AreEqual(flight.At(MIDDLE), fromSave.At(MIDDLE));
    }

    [TestMethod]
    [DataRow("bActive=\"1\"", "bActive=\"0\"")]
    [DataRow("bArchLaunch=\"1\"", "bArchLaunch=\"0\"")]
    [DataRow("bAllowInterrupt=\"0\"", "bAllowInterrupt=\"1\"")]
    [DataRow("TargetId=\"3\"", "TargetId=\"404\"")]
    [DataRow("Scale=\"2,2,2\"", "Scale=\"2,0,2\"")]
    public void UnavailableLaunchCannotProduceAUsableArc(string oldValue, string newValue)
    {
        using var input = _Mission(MISSION.Replace(oldValue, newValue, StringComparison.Ordinal));
        Assert.ThrowsExactly<InvalidDataException>(() => CryLaunchPadImporter.Read(input, PAD));
    }

    private static MemoryStream _Mission(string mission) => new(Encoding.UTF8.GetBytes(mission));
}
