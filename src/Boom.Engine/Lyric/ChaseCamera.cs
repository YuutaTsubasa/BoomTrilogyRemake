using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct ChaseCameraView(Vector3 Eye, Vector3 Forward, float FieldOfView);

public readonly record struct ChaseCamera(ChaseCameraPlan Plan, RoadCameraAim From, RoadCameraAim To, float Blend, float FromYaw,
    float Tether, float TetherGoal, float TetherSpeed, float RoadYaw)
{
    public const float ADDED_PITCH_DEGREES = 20f, TARGET_LIFT = .25f, TETHER_TOP_SPEED = 20f, TETHER_ACCELERATION = 68f, TETHER_GAIN = 20f;
    public const float FIELD_OF_VIEW_DEGREES = 70f;
    private const float STEP = 1f / RoadChase.HERTZ, DONE = 1f, HALF_TURN = 180f, FULL_TURN = 360f, SMOOTH_A = 3f, SMOOTH_B = 2f;
    private const float STOPPED = 0f, LEVEL = 0f;

    public RoadCameraAim Aim => To;
    public float Yaw => _Turn(FromYaw, _Yaw(To, RoadYaw), _Smooth(Blend));
    public float Pitch => float.Lerp(From.PitchDegrees, To.PitchDegrees, _Smooth(Blend));

    public static ChaseCamera Start(ChaseCameraPlan plan, Vector3 roadForward)
    {
        var road = _Heading(roadForward, LEVEL);
        return new(plan, plan.StartAim, plan.StartAim, DONE, _Yaw(plan.StartAim, road), plan.StartTether, plan.StartTether, STOPPED, road);
    }

    public ChaseCamera Step(Vector3 before, Vector3 after, Vector3? roadForward)
    {
        var road = roadForward is {} forward ? _Heading(forward, RoadYaw) : RoadYaw;
        var cued = Plan.Cues.Where(cue => cue.Entered(before, after)).Aggregate(this with { RoadYaw = road }, (camera, cue) => camera._Apply(cue));
        var blend = cued.To.TransitionSeconds > STOPPED ? MathF.Min(DONE, cued.Blend + STEP / cued.To.TransitionSeconds) : DONE;
        return cued._Pull() with { Blend = blend };
    }

    public ChaseCameraView View(Vector3 feet)
    {
        var yaw = Yaw * MathF.PI / HALF_TURN;
        var look = Pitch * MathF.PI / HALF_TURN;
        var raise = (Pitch + ADDED_PITCH_DEGREES) * MathF.PI / HALF_TURN;
        var ahead = new Vector3(-MathF.Sin(yaw), MathF.Cos(yaw), LEVEL);
        var anchor = feet + Vector3.UnitZ * TARGET_LIFT;
        var eye = anchor + (Vector3.UnitZ * MathF.Sin(raise) - ahead * MathF.Cos(raise)) * Tether;
        return new(eye, ahead * MathF.Cos(look) - Vector3.UnitZ * MathF.Sin(look), FIELD_OF_VIEW_DEGREES * MathF.PI / HALF_TURN);
    }

    private ChaseCamera _Apply(ChaseCameraCue cue)
    {
        var aimed = cue.Aim is {} aim
            ? this with { From = _Current(), FromYaw = Yaw, To = aim, Blend = STOPPED }
            : this;
        return cue.Tether is {} tether ? aimed with { TetherGoal = tether } : aimed;
    }

    private RoadCameraAim _Current() => To with { PitchDegrees = Pitch };

    private ChaseCamera _Pull()
    {
        var left = TetherGoal - Tether;
        var wanted = MathF.Min(TETHER_TOP_SPEED, TETHER_GAIN * MathF.Abs(left));
        var speed = wanted > TetherSpeed ? MathF.Min(wanted, TetherSpeed + TETHER_ACCELERATION * STEP) : wanted;
        var moved = MathF.Min(MathF.Abs(left), speed * STEP);
        return this with { Tether = Tether + MathF.CopySign(moved, left), TetherSpeed = speed };
    }

    private static float _Yaw(RoadCameraAim aim, float road) => aim.WorldAngle ? aim.AngleDegrees : road + aim.AngleDegrees;

    private static float _Heading(Vector3 forward, float fallback) =>
        forward.X == LEVEL && forward.Y == LEVEL ? fallback : MathF.Atan2(-forward.X, forward.Y) * HALF_TURN / MathF.PI;

    private static float _Turn(float from, float to, float amount)
    {
        var delta = ((to - from) % FULL_TURN + FULL_TURN + HALF_TURN) % FULL_TURN - HALF_TURN;
        return from + delta * amount;
    }

    private static float _Smooth(float amount) => amount * amount * (SMOOTH_A - SMOOTH_B * amount);
}
