using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseCameraChecks
{
    private const string CUE = "cue";
    private const float START_PITCH = 5f, START_TETHER = 4f, CUE_PITCH = 0f, CUE_TETHER = 11f, BLEND = .2f, WORLD_YAW = 160f;
    private const float TOLERANCE = .001f, LOOSE = .05f, HALF_TURN = 180f, LEVEL = 0f, INSIDE = 10f, BOX = 2f;
    private const int BLEND_TICKS = 12, MEASURED_TICKS = 40, FIRST = 1;
    private static readonly RoadCameraAim START = new(LEVEL, START_PITCH, FULL, false, false, true, BLEND);
    private const float FULL = 1f;

    [TestMethod]
    public void TheCameraSitsTetherBehindAtPitchPlusTheAddedPitchAndLooksDownByPitch()
    {
        var camera = ChaseCamera.Start(_Plan(), Vector3.UnitY);
        var view = camera.View(Vector3.Zero);
        var raise = (START_PITCH + ChaseCamera.ADDED_PITCH_DEGREES) * MathF.PI / HALF_TURN;

        var anchor = Vector3.UnitZ * ChaseCamera.TARGET_LIFT;
        Assert.AreEqual(START_TETHER, Vector3.Distance(anchor, view.Eye), TOLERANCE);
        Assert.AreEqual(-START_TETHER * MathF.Cos(raise), view.Eye.Y, TOLERANCE);
        Assert.AreEqual(ChaseCamera.TARGET_LIFT + START_TETHER * MathF.Sin(raise), view.Eye.Z, TOLERANCE);
        Assert.AreEqual(-MathF.Sin(START_PITCH * MathF.PI / HALF_TURN), view.Forward.Z, TOLERANCE);
        Assert.AreEqual(LEVEL, view.Eye.X, TOLERANCE);
        Assert.AreEqual(ChaseCamera.FIELD_OF_VIEW_DEGREES * MathF.PI / HALF_TURN, view.FieldOfView, TOLERANCE);
    }

    [TestMethod]
    public void ACueEasesThePitchOverItsTransitionAndPullsTheTetherAtTheTopSpeed()
    {
        var camera = ChaseCamera.Start(_Plan(), Vector3.UnitY);
        var entered = camera.Step(Vector3.Zero, new(INSIDE, LEVEL, LEVEL), Vector3.UnitY);
        var halfway = _Run(entered, BLEND_TICKS / (int)(FULL + FULL) - FIRST);
        var blended = _Run(entered, BLEND_TICKS - FIRST);
        var settled = _Run(entered, MEASURED_TICKS);

        Assert.AreEqual((START_PITCH + CUE_PITCH) / (FULL + FULL), halfway.Pitch, LOOSE);
        Assert.AreEqual(CUE_PITCH, blended.Pitch, TOLERANCE);
        Assert.AreEqual(CUE_TETHER, settled.Tether, LOOSE);
        Assert.IsLessThanOrEqualTo(ChaseCamera.TETHER_TOP_SPEED + TOLERANCE, Enumerable.Range(FIRST, MEASURED_TICKS)
            .Select(ticks => _Run(entered, ticks).TetherSpeed).Max());
    }

    [TestMethod]
    public void ARoadAngleTurnsWithTheRoadButAWorldAngleDoesNot()
    {
        var camera = ChaseCamera.Start(_Plan(), Vector3.UnitY);
        var turned = camera.Step(Vector3.Zero, Vector3.Zero, Vector3.UnitX);
        var world = ChaseCamera.Start(_Plan() with { StartAim = START with { WorldAngle = true, AngleDegrees = WORLD_YAW } }, Vector3.UnitY)
            .Step(Vector3.Zero, Vector3.Zero, Vector3.UnitX);

        Assert.AreEqual(-HALF_TURN / (FULL + FULL), turned.Yaw, TOLERANCE);
        Assert.AreEqual(WORLD_YAW, world.Yaw, TOLERANCE);
    }

    private static ChaseCamera _Run(ChaseCamera camera, int ticks) =>
        Enumerable.Range(FIRST, ticks).Aggregate(camera, (current, _) => current.Step(Vector3.Zero, Vector3.Zero, Vector3.UnitY));

    private static ChaseCameraPlan _Plan()
    {
        var box = new ChaseTrigger(new(INSIDE, LEVEL, LEVEL), Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, new(-BOX), new(BOX));
        return new(START, START_TETHER, [new(CUE, box, START with { PitchDegrees = CUE_PITCH }, CUE_TETHER)]);
    }
}
