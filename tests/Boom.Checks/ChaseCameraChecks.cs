using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseCameraChecks
{
    private const string CUE = "cue";
    private const float START_PITCH = 5f, START_TETHER = 4f, CUE_PITCH = 0f, CUE_TETHER = 11f, BLEND = .2f, WORLD_YAW = 160f, FULL = 1f;
    private const float TOLERANCE = .001f, HALF_TURN = 180f, LEVEL = 0f, INSIDE = 10f, BOX = 2f, QUARTER_TURN = 90f;
    private const float SETTLED = .01f, SECONDS = 1.5f;
    private const int FIRST = 1, LIMIT = 600, SETTLING = 3, NONE = 0;
    private const long START_OF_FILE = 0;
    private const float STEEP = 30f, CUE_AT = 3f, ROAD_BOX = 1f;
    private const string INTRO = "intro", MIDDLE = "middle";
    private static readonly RoadCameraAim START = new(LEVEL, START_PITCH, FULL, false, false, true, BLEND);

    [TestMethod]
    public void TheCameraSitsTetherBehindAtPitchPlusTheAddedPitchAndLooksDownByPitch()
    {
        var view = ChaseCamera.Start(_Plan(), Vector3.UnitY).View(Vector3.Zero);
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
    public void ACueSpeedsThePitchAndTetherUpToTheirTopSpeedsThenSettles()
    {
        var step = FULL / RoadChase.HERTZ;
        var entered = ChaseCamera.Start(_Plan(), Vector3.UnitY).Step(_Plan(), Vector3.Zero, new(INSIDE, LEVEL, LEVEL), Vector3.UnitY);
        var path = Enumerable.Range(FIRST, (int)(SECONDS * RoadChase.HERTZ)).Select(ticks => _Run(_Plan(), entered, ticks)).ToArray();

        Assert.AreEqual(-ChaseCamera.PITCH_EASE.Push * step, entered.Pitch.Speed, TOLERANCE);
        Assert.AreEqual(ChaseCamera.TETHER_EASE.Push * step, entered.Tether.Speed, TOLERANCE);
        Assert.IsLessThanOrEqualTo(ChaseCamera.PITCH_EASE.TopSpeed + TOLERANCE, path.Max(camera => MathF.Abs(camera.Pitch.Speed)));
        Assert.AreEqual(ChaseCamera.TETHER_EASE.TopSpeed, path.Max(camera => camera.Tether.Speed), TOLERANCE);
        Assert.AreEqual(CUE_PITCH, path[^FIRST].Pitch.Value, SETTLED);
        Assert.AreEqual(CUE_TETHER, path[^FIRST].Tether.Value, SETTLED);
    }

    [TestMethod]
    public void ARoadAngleTurnsWithTheRoadButAWorldAngleDoesNot()
    {
        var turned = ChaseCamera.Start(_Plan(), Vector3.UnitY).Step(_Plan(), Vector3.Zero, Vector3.Zero, Vector3.UnitX);
        var worldPlan = _Plan() with { StartAim = START with { WorldAngle = true, AngleDegrees = WORLD_YAW } };
        var world = ChaseCamera.Start(worldPlan, Vector3.UnitY).Step(worldPlan, Vector3.Zero, Vector3.Zero, Vector3.UnitX);

        Assert.AreEqual(-QUARTER_TURN, turned.Yaw, TOLERANCE);
        Assert.AreEqual(WORLD_YAW, world.Yaw, TOLERANCE);
    }

    [TestMethod]
    public void SwitchingToAWorldAngleKeepsTheViewAndTurnsTheShortWay()
    {
        var plan = _Plan() with { Cues = [new(CUE, _Box(), START with { WorldAngle = true, AngleDegrees = -WORLD_YAW })] };
        var entered = ChaseCamera.Start(plan, Vector3.UnitY).Step(plan, Vector3.Zero, new(INSIDE, LEVEL, LEVEL), -Vector3.UnitY);

        Assert.AreEqual(HALF_TURN, MathF.Abs(entered.Yaw), FULL);
        Assert.IsGreaterThan(LEVEL, entered.Angle.Speed);
        var settled = _Run(plan, entered, (int)(SECONDS * RoadChase.HERTZ)).Yaw * MathF.PI / HALF_TURN;
        var goal = -WORLD_YAW * MathF.PI / HALF_TURN;
        Assert.AreEqual(MathF.Cos(goal), MathF.Cos(settled), SETTLED);
        Assert.AreEqual(MathF.Sin(goal), MathF.Sin(settled), SETTLED);
    }

    [TestMethod]
    public void AResumedSaveKeepsTheCameraMidMove()
    {
        var cue = new ChaseCameraCue(CUE, new(Vector3.UnitY * CUE_AT, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, new(-ROAD_BOX), new(ROAD_BOX)),
            START with { PitchDegrees = STEEP });
        var stage = ChaseStoryChecks.Stage() with { Camera = new ChaseCameraPlan(START, START_TETHER, [cue]) };
        var story = stage.Begin();
        story.FinishMovie(INTRO);
        _Until(story, () => story.State.Camera?.Aim.PitchDegrees == STEEP && story.State.Movie == null);
        Enumerable.Range(FIRST, SETTLING).ToList().ForEach(_ => story.Step(default));

        using var save = new MemoryStream();
        story.State.Write(save);
        save.Position = START_OF_FILE;
        var resumed = stage.Begin(ChaseStoryState.Read(save));
        story.Step(default);
        resumed.Step(default);

        Assert.AreEqual(STEEP, resumed.State.Camera?.Aim.PitchDegrees);
        Assert.AreNotEqual(LEVEL, resumed.State.Camera?.Pitch.Speed);
        Assert.AreEqual(story.State.Camera?.View(story.Feet), resumed.State.Camera?.View(resumed.Feet));
    }

    private static void _Until(ChaseStory story, Func<bool> done, int left = LIMIT)
    {
        Assert.IsGreaterThan(NONE, left);
        story.FinishMovie(MIDDLE);
        if (done())
            return;

        story.Step(default);
        _Until(story, done, left - FIRST);
    }

    private static ChaseCamera _Run(ChaseCameraPlan plan, ChaseCamera camera, int ticks) =>
        Enumerable.Range(FIRST, ticks).Aggregate(camera, (current, _) => current.Step(plan, Vector3.Zero, Vector3.Zero, null));

    private static ChaseTrigger _Box() => new(new(INSIDE, LEVEL, LEVEL), Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, new(-BOX), new(BOX));

    private static ChaseCameraPlan _Plan() => new(START, START_TETHER, [new(CUE, _Box(), START with { PitchDegrees = CUE_PITCH }, CUE_TETHER)]);
}
