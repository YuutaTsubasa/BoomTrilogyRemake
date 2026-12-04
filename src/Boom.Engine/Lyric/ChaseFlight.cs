using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public sealed class ChaseFlight
{
    private const int FIRST = 0, NEXT = 1;
    private const float MIN_SECONDS = .2f, MIN_SPEED = 1, HALF = .5f, STEP = 1f / RoadChase.HERTZ, GRAVITY = 25;
    private readonly Vector3 _start;
    private readonly Vector3 _target;
    private readonly Vector3 _velocity;
    public int Frames { get; }

    public ChaseFlight(Vector3 start, Vector3 target, float speed, float duration)
    {
        if (!_Finite(start) || !_Finite(target) || !float.IsFinite(speed) || speed <= FIRST
            || !float.IsFinite(duration) || duration < FIRST)
            throw new ArgumentException("A chase flight requires finite endpoints, positive speed and nonnegative duration.");

        _start = start;
        _target = target;
        var delta = target - start;
        var time = duration > FIRST ? duration : Math.Max(MIN_SECONDS, delta.Length() / Math.Max(MIN_SPEED, speed));
        Frames = checked((int)MathF.Ceiling(time / STEP));
        time = Frames * STEP;
        _velocity = delta / time + Vector3.UnitZ * (GRAVITY * (time - STEP) * HALF);
    }

    public Vector3 At(int frame)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(frame, Frames);
        if (frame == Frames)
            return _target;

        var time = frame * STEP;
        return _start + _velocity * time - Vector3.UnitZ * (GRAVITY * HALF * time * ((frame - NEXT) * STEP));
    }

    private static bool _Finite(Vector3 point) => float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z);
}
