using System.Numerics;

namespace Boom.Remake.Engine;

public enum ProximityClip { Open, Close, Idle }

public readonly record struct ProximityCycle(long Start, bool Inside);

public sealed class ProximityAnimation
{
    private const float FIRST_FRAME = 0f;
    private readonly float _rangeSquared, _framesPerTick, _opening, _closing;
    private readonly float? _idle;

    public ProximityAnimation(float radius, float framesPerTick, float openingFrames, float closingFrames, float? idleFrames = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        if (!float.IsFinite(radius))
            throw new ArgumentOutOfRangeException(nameof(radius));

        _Positive(framesPerTick, nameof(framesPerTick));
        _Positive(openingFrames, nameof(openingFrames));
        _Positive(closingFrames, nameof(closingFrames));
        if (idleFrames is {} idle)
            _Positive(idle, nameof(idleFrames));

        (_rangeSquared, _framesPerTick, _opening, _closing, _idle) = (radius * radius, framesPerTick, openingFrames, closingFrames, idleFrames);
    }

    public ProximityCycle? Advance(ProximityCycle? cycle, long tick, Vector3 actor, Vector3 origin)
    {
        var inside = Vector3.DistanceSquared(actor, origin) <= _rangeSquared;
        if (inside != (cycle?.Inside == true))
            return new(tick, inside);

        return cycle is { Inside: false } closing && _Age(tick, closing.Start) >= _closing ? null : cycle;
    }

    public (ProximityClip Clip, float Frame) Sample(ProximityCycle? cycle, long tick)
    {
        if (cycle is not {} active)
            return (ProximityClip.Open, FIRST_FRAME);

        var frame = _Age(tick, active.Start);
        if (!active.Inside)
            return (ProximityClip.Close, Math.Min(frame, _closing));

        return _idle is {} idle && frame >= _opening ? (ProximityClip.Idle, (frame - _opening) % idle)
            : (ProximityClip.Open, Math.Min(frame, _opening));
    }

    private float _Age(long tick, long start) => (float)Math.Max(FIRST_FRAME, (double)tick - start) * _framesPerTick;

    private static void _Positive(float value, string parameter)
    {
        if (!float.IsFinite(value) || value <= FIRST_FRAME)
            throw new ArgumentOutOfRangeException(parameter);
    }
}
