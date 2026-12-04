using System.Numerics;

namespace Boom.Remake.Engine;

public readonly record struct HandheldHintDisplay(string? Post, long Until);

public sealed class HandheldHintTrigger
{
    private const float MIN_RADIUS = 0f;
    private readonly float _radiusSquared;
    private readonly long _holdTicks;

    public HandheldHintTrigger(float radius, long holdTicks)
    {
        if (!float.IsFinite(radius) || radius < MIN_RADIUS)
            throw new ArgumentOutOfRangeException(nameof(radius));

        ArgumentOutOfRangeException.ThrowIfNegative(holdTicks);
        _radiusSquared = radius * radius;
        _holdTicks = holdTicks;
    }

    public bool Contains(Vector3 feet, float playerHeight, Vector3 post)
    {
        var nearest = feet with { Y = Math.Clamp(post.Y, feet.Y, feet.Y + playerHeight) };
        return Vector3.DistanceSquared(post, nearest) <= _radiusSquared;
    }

    public HandheldHintDisplay Advance(HandheldHintDisplay current, string? nearby, long tick)
    {
        if (nearby != null)
            return new(nearby, checked(tick + _holdTicks));

        return current.Post != null && tick >= current.Until ? default : current;
    }
}
