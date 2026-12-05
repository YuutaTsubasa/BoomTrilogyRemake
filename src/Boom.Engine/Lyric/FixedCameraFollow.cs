using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct FixedCameraFollow(FixedCameraShot Shot, float Yaw, CameraFollow Pitch)
{
    public const float LOOK_LIFT = .5f;
    private const float PITCH_PUSH = 3600f, PITCH_DRAG = 0f, PITCH_TOP = 50.5f, PITCH_GAIN = 16.83f;
    private const float HALF_TURN = 180f, FULL_TURN = 360f, STOPPED = 0f, STEP = 1f / RoadChase.HERTZ;

    public static readonly CameraEase PITCH_EASE = new(PITCH_PUSH, PITCH_DRAG, PITCH_TOP, PITCH_GAIN);

    public float BaseYaw => _Yaw(Shot.Forward);
    public float BasePitch => _Pitch(Shot.Forward);

    public static FixedCameraFollow Cut(FixedCameraShot shot, Vector3 feet)
    {
        var start = new FixedCameraFollow(shot, _Yaw(shot.Forward), new(_Pitch(shot.Forward), STOPPED));
        var look = start._Look(feet);
        return start with { Yaw = start._Clamped(look), Pitch = new(start._Window(_Pitch(look), _Pitch(look)), STOPPED) };
    }

    public FixedCameraFollow Step(Vector3 feet)
    {
        var look = _Look(feet);
        return this with { Yaw = _Clamped(look), Pitch = PITCH_EASE.Toward(Pitch, _Window(_Pitch(look), Pitch.Value), STEP) };
    }

    public ChaseCameraView View()
    {
        var yaw = Yaw * MathF.PI / HALF_TURN;
        var pitch = Pitch.Value * MathF.PI / HALF_TURN;
        var ahead = new Vector3(-MathF.Sin(yaw), MathF.Cos(yaw), STOPPED);
        return new(Shot.Eye, ahead * MathF.Cos(pitch) + Vector3.UnitZ * MathF.Sin(pitch), Shot.FieldOfView);
    }

    private Vector3 _Look(Vector3 feet) => feet + Vector3.UnitZ * LOOK_LIFT - Shot.Eye;

    private float _Clamped(Vector3 look) =>
        BaseYaw + Math.Clamp(_Wrap(_Yaw(look) - BaseYaw), -Shot.LimitYawDegrees, Shot.LimitYawDegrees);

    private float _Window(float wanted, float held) => wanted < BasePitch - Shot.LimitPitchDegrees
        ? BasePitch - Shot.LimitPitchDegrees
        : wanted > BasePitch + Shot.LimitPitchDegrees
            ? BasePitch + Shot.LimitPitchDegrees
            : held;

    private static float _Yaw(Vector3 direction) => MathF.Atan2(-direction.X, direction.Y) * HALF_TURN / MathF.PI;

    private static float _Pitch(Vector3 direction) =>
        MathF.Atan2(direction.Z, MathF.Sqrt(direction.X * direction.X + direction.Y * direction.Y)) * HALF_TURN / MathF.PI;

    private static float _Wrap(float degrees) => ((degrees % FULL_TURN) + FULL_TURN + HALF_TURN) % FULL_TURN - HALF_TURN;
}
