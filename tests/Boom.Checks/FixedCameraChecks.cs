using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class FixedCameraChecks
{
    private const string SHOT = "shot", ENTER = "enter", LEAVE = "leave";
    private const float TOLERANCE = .001f, FAR = 20f, SIDE = 5f, HIGH = 30f, LOW = -30f, LIMIT = 10f, WIDE = 180f, ZERO = 0f, FULL = 1f;
    private const float FIELD_OF_VIEW = 1.0471976f, HALF_TURN = 180f, BOX = 2f, INSIDE = 10f, OUT = 40f, PITCH = 5f, TETHER = 4f, BLEND = .2f;
    private const int TICKS = 120, FIRST = 1;
    private static readonly FixedCameraShot STILL = new(SHOT, Vector3.Zero, Vector3.UnitY, Vector3.UnitZ, FIELD_OF_VIEW, ZERO, ZERO);
    private static readonly FixedCameraShot TRACKING = STILL with { LimitYawDegrees = WIDE, LimitPitchDegrees = LIMIT };

    [TestMethod]
    public void AShotWithoutLimitsKeepsItsPoseWhereverThePlayerIs()
    {
        var view = FixedCameraFollow.Cut(STILL, new(SIDE, FAR, HIGH)).Step(new(-SIDE, FAR, LOW)).View();

        Assert.AreEqual(Vector3.Zero, view.Eye);
        Assert.AreEqual(ZERO, Vector3.Distance(Vector3.UnitY, view.Forward), TOLERANCE);
        Assert.AreEqual(FIELD_OF_VIEW, view.FieldOfView, TOLERANCE);
    }

    [TestMethod]
    public void ATrackingShotTurnsToThePlayerAndHoldsItsPitchInsideTheWindow()
    {
        var above = FixedCameraFollow.Cut(TRACKING, new(-FAR, FAR, HIGH));
        var inside = above.Step(new(-FAR, FAR, ZERO));
        var below = Enumerable.Range(FIRST, TICKS).Aggregate(inside, (shot, _) => shot.Step(new(-FAR, FAR, LOW)));

        Assert.AreEqual(HALF_TURN / (FULL + FULL + FULL + FULL), above.Yaw, TOLERANCE);
        Assert.AreEqual(LIMIT, above.Pitch.Value, TOLERANCE);
        Assert.AreEqual(LIMIT, inside.Pitch.Value, TOLERANCE);
        Assert.AreEqual(-LIMIT, below.Pitch.Value, TOLERANCE);
        Assert.IsLessThanOrEqualTo(FixedCameraFollow.PITCH_EASE.TopSpeed / RoadChase.HERTZ + TOLERANCE,
            MathF.Abs(inside.Step(new(-FAR, FAR, LOW)).Pitch.Value - inside.Pitch.Value));
    }

    [TestMethod]
    public void TriggersCutToTheShotAndReleaseItBackToTheRoad()
    {
        var aim = new RoadCameraAim(ZERO, PITCH, FULL, false, false, true, BLEND);
        var plan = new ChaseCameraPlan(aim, TETHER, [new(ENTER, _Box(INSIDE), Fixed: STILL), new(LEAVE, _Box(OUT), Release: SHOT)]);
        var road = ChaseCamera.Start(plan, Vector3.UnitY);
        var shot = road.Step(plan, Vector3.Zero, new(INSIDE, ZERO, ZERO), Vector3.UnitY);
        var back = shot.Step(plan, new(INSIDE, ZERO, ZERO), new(OUT, ZERO, ZERO), Vector3.UnitY);

        Assert.AreEqual(Vector3.Zero, shot.View(new(INSIDE, ZERO, ZERO)).Eye);
        Assert.IsNull(back.Fixed);
        Assert.AreNotEqual(Vector3.Zero, back.View(new(OUT, ZERO, ZERO)).Eye);
    }

    private static ChaseTrigger _Box(float x) => new(new(x, ZERO, ZERO), Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, new(-BOX), new(BOX));
}
