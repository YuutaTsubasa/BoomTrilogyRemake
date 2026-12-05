using System.Numerics;
using System.Text;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseCameraImportChecks
{
    private const string MOVIE = "intro", AIM_TRIGGER = "aim trigger", FIXED_TRIGGER = "fixed trigger", RELEASE_TRIGGER = "release trigger";
    private const string CAMERA = "high camera";
    private const float START_PITCH = 5f, START_TETHER = 4f, PITCH = 20f, ANGLE = 160f, TETHER = 8f, CENTER = -.5f, BLEND = .2f;
    private const float FIELD_OF_VIEW = 1.0471976f, LIMIT = 180f, TOLERANCE = .0001f;
    private const string MISSION = """
        <Mission><Objects>
          <Entity EntityClass="ProximityTrigger" EntityId="1" EntityGuid="A1" Name="aim trigger" Pos="10,0,0"><Properties DimX="4" DimY="4" DimZ="4"/></Entity>
          <Entity EntityClass="ProximityTrigger" EntityId="2" EntityGuid="A2" Name="fixed trigger" Pos="20,0,0"><Properties DimX="4" DimY="4" DimZ="4"/></Entity>
          <Entity EntityClass="ProximityTrigger" EntityId="3" EntityGuid="A3" Name="release trigger" Pos="30,0,0"><Properties DimX="4" DimY="4" DimZ="4"/></Entity>
          <Entity EntityClass="ProximityTrigger" EntityId="4" EntityGuid="A4" Name="story trigger" Pos="40,0,0"><Properties DimX="4" DimY="4" DimZ="4"/></Entity>
          <Entity EntityClass="CameraSource" EntityId="5" EntityGuid="C1" Name="high camera" Pos="1,2,3" Rotate="0.70710678,0.70710678,0,0" FOV="1.0471976"/>
          <Entity EntityClass="Controller" EntityId="6">
            <FlowGraph enabled="1"><Nodes>
              <Node Id="1" Class="Animations:PlayBinkFMV"><Inputs video="intro"/></Node>
              <Node Id="2" Class="BRB:GetBRBPlayer"/>
              <Node Id="3" Class="BRBCamera:RoadCamAdjust"><Inputs Angle="0" Pitch="5" Center="1" WorldAngle="0" HoldRoadCam="0" Straight="1" TransitionTime="0.2"/></Node>
              <Node Id="4" Class="BRBCamera:SetTether"><Inputs Tether="4"/></Node>
              <Node Id="5" Class="entity:ProximityTrigger" EntityGUID_64="a1"/>
              <Node Id="6" Class="BRBCamera:RoadCamAdjust"><Inputs Angle="160" Pitch="20" Center="-0.5" WorldAngle="1" HoldRoadCam="1" Straight="1" TransitionTime="0.2"/></Node>
              <Node Id="7" Class="BRBCamera:SetTether"><Inputs Tether="8"/></Node>
              <Node Id="8" Class="entity:ProximityTrigger" EntityGUID_64="a2"/>
              <Node Id="9" Class="BRBCamera:FixedCamera" EntityGUID_64="c1"><Inputs LimitYaw="180" LimitPitch="180"/></Node>
              <Node Id="10" Class="entity:ProximityTrigger" EntityGUID_64="a3"/>
              <Node Id="11" Class="BRBCamera:FixedCamera" EntityGUID_64="c1"/>
              <Node Id="12" Class="BRBCamera:SetScreenCenter"><Inputs Center="-1"/></Node>
              <Node Id="13" Class="entity:ProximityTrigger" EntityGUID_64="a4"/>
              <Node Id="14" Class="Animations:PlaySequence"/>
              <Node Id="15" Class="Animations:PlayBinkFMV"><Inputs video="later"/></Node>
            </Nodes><Edges>
              <Edge enabled="1" nodeOut="1" portOut="Done" nodeIn="2" portIn="update"/>
              <Edge enabled="1" nodeOut="2" portOut="Sonic" nodeIn="3" portIn="Set"/>
              <Edge enabled="1" nodeOut="2" portOut="Sonic" nodeIn="4" portIn="Enable"/>
              <Edge enabled="1" nodeOut="5" portOut="Enter" nodeIn="6" portIn="Set"/>
              <Edge enabled="1" nodeOut="5" portOut="Enter" nodeIn="7" portIn="Enable"/>
              <Edge enabled="1" nodeOut="8" portOut="Enter" nodeIn="9" portIn="Enable"/>
              <Edge enabled="1" nodeOut="10" portOut="Enter" nodeIn="11" portIn="Disable"/>
              <Edge enabled="1" nodeOut="10" portOut="Enter" nodeIn="12" portIn="Enable"/>
              <Edge enabled="1" nodeOut="13" portOut="Enter" nodeIn="14" portIn="Trigger"/>
              <Edge enabled="1" nodeOut="13" portOut="Enter" nodeIn="1" portIn="Play"/>
            </Edges></FlowGraph>
          </Entity>
        </Objects></Mission>
        """;

    [TestMethod]
    public void TheOpeningMovieSetsTheStartAndTriggersChangeTheCamera()
    {
        using var mission = _Stream(MISSION);
        var plan = CryChaseCameraImporter.Read(mission, MOVIE);

        Assert.AreEqual(new RoadCameraAim(AHEAD, START_PITCH, FULL_CENTER, false, false, true, BLEND), plan.StartAim);
        Assert.AreEqual(START_TETHER, plan.StartTether);
        CollectionAssert.AreEqual(new[] { AIM_TRIGGER, FIXED_TRIGGER, RELEASE_TRIGGER }, plan.Cues.Select(cue => cue.Name).ToArray());

        var aim = plan.Cues[FIRST];
        Assert.AreEqual(new RoadCameraAim(ANGLE, PITCH, CENTER, true, true, true, BLEND), aim.Aim);
        Assert.AreEqual(TETHER, aim.Tether);
        Assert.IsTrue(aim.Entered(Vector3.Zero, new(AIM_X, ORIGIN, ORIGIN)));

        var shot = plan.Cues[FIXED].Fixed!.Value;
        Assert.AreEqual(CAMERA, shot.Name);
        Assert.AreEqual(new Vector3(EYE_X, EYE_Y, EYE_Z), shot.Eye);
        Assert.AreEqual(Vector3.UnitZ.Z, shot.Forward.Z, TOLERANCE);
        Assert.AreEqual(FIELD_OF_VIEW, shot.FieldOfView);
        Assert.AreEqual(LIMIT, shot.LimitYawDegrees);

        var release = plan.Cues[RELEASE];
        Assert.AreEqual(CAMERA, release.Release);
        Assert.AreEqual(-FULL_CENTER, release.ScreenCenter);
    }

    [TestMethod]
    public void TheCameraPlanSurvivesTheBundle()
    {
        using var mission = _Stream(MISSION);
        var plan = CryChaseCameraImporter.Read(mission, MOVIE);
        using var bundle = new MemoryStream();
        plan.Write(bundle);
        bundle.Position = START;
        var copy = ChaseCameraPlan.Read(bundle);

        Assert.AreEqual(plan.StartAim, copy.StartAim);
        CollectionAssert.AreEqual(plan.Cues.Select(cue => (cue.Name, cue.Aim, cue.Tether, cue.ScreenCenter, cue.Fixed, cue.Release)).ToArray(),
            copy.Cues.Select(cue => (cue.Name, cue.Aim, cue.Tether, cue.ScreenCenter, cue.Fixed, cue.Release)).ToArray());
        Assert.IsTrue(copy.Cues[FIRST].Entered(Vector3.Zero, new(AIM_X, ORIGIN, ORIGIN)));
    }

    [TestMethod]
    [DataRow("nodeIn=\"4\" portIn=\"Enable\"", "nodeIn=\"4\" portIn=\"ActorID\"")]
    [DataRow("nodeIn=\"3\" portIn=\"Set\"", "nodeIn=\"3\" portIn=\"Pitch\"")]
    [DataRow("nodeOut=\"1\" portOut=\"Done\" nodeIn=\"2\" portIn=\"update\"/>", "nodeOut=\"1\" portOut=\"Done\" nodeIn=\"15\" portIn=\"Play\"/><Edge enabled=\"1\" nodeOut=\"15\" portOut=\"Done\" nodeIn=\"2\" portIn=\"update\"/>")]
    [DataRow("video=\"intro\"", "video=\"other\"")]
    [DataRow("nodeOut=\"8\" portOut=\"Enter\" nodeIn=\"9\" portIn=\"Enable\"", "nodeOut=\"5\" portOut=\"Enter\" nodeIn=\"4\" portIn=\"Enable\"")]
    [DataRow("Pitch=\"20\"", "Pitch=\"steep\"")]
    public void AMissingStartOrAConflictingTriggerIsAnError(string source, string replacement)
    {
        using var mission = _Stream(MISSION.Replace(source, replacement, StringComparison.Ordinal));
        Assert.ThrowsExactly<InvalidDataException>(() => CryChaseCameraImporter.Read(mission, MOVIE));
    }

    private const float FULL_CENTER = 1f, AIM_X = 10f, EYE_X = 1f, EYE_Y = 2f, EYE_Z = 3f;
    private const float AHEAD = 0f, ORIGIN = 0f;
    private const int FIRST = 0, FIXED = 1, RELEASE = 2;
    private const long START = 0;

    private static MemoryStream _Stream(string value) => new(Encoding.UTF8.GetBytes(value));
}
