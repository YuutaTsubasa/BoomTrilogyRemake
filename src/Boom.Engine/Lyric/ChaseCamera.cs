using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct ChaseCameraView(Vector3 Eye, Vector3 Forward, float FieldOfView);

public readonly record struct ChaseCamera(ChaseCameraPlan Plan, RoadCameraAim Aim, CameraFollow Angle, CameraFollow Pitch, CameraFollow Tether,
    float TetherGoal, float RoadYaw, FixedCameraFollow? Fixed = null)
{
    public const float ADDED_PITCH_DEGREES = 20f, TARGET_LIFT = .25f, FIELD_OF_VIEW_DEGREES = 70f;
    private const float PITCH_PUSH = 135f, PITCH_DRAG = 1.57f, PITCH_TOP = 23.62f, PITCH_GAIN = 16.83f;
    private const float ANGLE_PUSH = 720f, ANGLE_DRAG = .785f, ANGLE_TOP = 90f, ANGLE_GAIN = 31.3f;
    private const float TETHER_PUSH = 20f, TETHER_DRAG = .796f, TETHER_TOP = 10.5f, TETHER_GAIN = 16.83f;
    private const float STEP = 1f / RoadChase.HERTZ, HALF_TURN = 180f, FULL_TURN = 360f, STOPPED = 0f, LEVEL = 0f;

    public static readonly CameraEase PITCH_EASE = new(PITCH_PUSH, PITCH_DRAG, PITCH_TOP, PITCH_GAIN);
    public static readonly CameraEase ANGLE_EASE = new(ANGLE_PUSH, ANGLE_DRAG, ANGLE_TOP, ANGLE_GAIN);
    public static readonly CameraEase TETHER_EASE = new(TETHER_PUSH, TETHER_DRAG, TETHER_TOP, TETHER_GAIN);

    public float Yaw => Aim.WorldAngle ? Angle.Value : RoadYaw + Angle.Value;

    public static ChaseCamera Start(ChaseCameraPlan plan, Vector3 roadForward) => new(plan, plan.StartAim,
        new(plan.StartAim.AngleDegrees, STOPPED), new(plan.StartAim.PitchDegrees, STOPPED), new(plan.StartTether, STOPPED),
        plan.StartTether, _Heading(roadForward, LEVEL));

    public ChaseCamera Step(Vector3 before, Vector3 after, Vector3? roadForward)
    {
        var road = roadForward is {} forward ? _Heading(forward, RoadYaw) : RoadYaw;
        var cued = Plan.Cues.Where(cue => cue.Entered(before, after)).Aggregate(this with { RoadYaw = road }, (camera, cue) => camera._Apply(cue, after));
        return cued with
        {
            Fixed = cued.Fixed?.Step(after),
            Angle = ANGLE_EASE.Toward(cued.Angle, cued.Angle.Value + _Wrap(cued.Aim.AngleDegrees - cued.Angle.Value), STEP),
            Pitch = PITCH_EASE.Toward(cued.Pitch, cued.Aim.PitchDegrees, STEP),
            Tether = TETHER_EASE.Toward(cued.Tether, cued.TetherGoal, STEP),
        };
    }

    public ChaseCameraView View(Vector3 feet) => Fixed?.View() ?? _Road(feet);

    private ChaseCameraView _Road(Vector3 feet)
    {
        var yaw = Yaw * MathF.PI / HALF_TURN;
        var look = Pitch.Value * MathF.PI / HALF_TURN;
        var raise = (Pitch.Value + ADDED_PITCH_DEGREES) * MathF.PI / HALF_TURN;
        var ahead = new Vector3(-MathF.Sin(yaw), MathF.Cos(yaw), LEVEL);
        var anchor = feet + Vector3.UnitZ * TARGET_LIFT;
        var eye = anchor + (Vector3.UnitZ * MathF.Sin(raise) - ahead * MathF.Cos(raise)) * Tether.Value;
        return new(eye, ahead * MathF.Cos(look) - Vector3.UnitZ * MathF.Sin(look), FIELD_OF_VIEW_DEGREES * MathF.PI / HALF_TURN);
    }

    private ChaseCamera _Apply(ChaseCameraCue cue, Vector3 feet)
    {
        var released = cue.Release != null ? this with { Fixed = null } : this;
        var shot = cue.Fixed is {} fixedShot ? released with { Fixed = FixedCameraFollow.Cut(fixedShot, feet) } : released;
        return shot._Aimed(cue);
    }

    private ChaseCamera _Aimed(ChaseCameraCue cue)
    {
        var aimed = cue.Aim is {} aim
            ? this with { Aim = aim, Angle = aim.WorldAngle == Aim.WorldAngle ? Angle : Angle with { Value = aim.WorldAngle ? Yaw : _Wrap(Yaw - RoadYaw) } }
            : this;
        return cue.Tether is {} tether ? aimed with { TetherGoal = tether } : aimed;
    }

    private static float _Heading(Vector3 forward, float fallback) =>
        forward.X == LEVEL && forward.Y == LEVEL ? fallback : MathF.Atan2(-forward.X, forward.Y) * HALF_TURN / MathF.PI;

    private static float _Wrap(float degrees) => ((degrees % FULL_TURN) + FULL_TURN + HALF_TURN) % FULL_TURN - HALF_TURN;
}
