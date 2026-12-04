using System.Numerics;

namespace Boom.Remake.Engine;

public sealed class LyricCrownPickup
{
    private const float MIN_HEIGHT = 0f, MIN_RADIUS = 0f;
    private readonly float _height, _radiusSquared;

    public LyricCrownPickup(float height, float radius)
    {
        if (!float.IsFinite(height) || height < MIN_HEIGHT)
            throw new ArgumentOutOfRangeException(nameof(height));

        if (!float.IsFinite(radius) || radius < MIN_RADIUS)
            throw new ArgumentOutOfRangeException(nameof(radius));

        (_height, _radiusSquared) = (height, radius * radius);
    }

    public bool Touches(Vector3 feet, Vector3 crown)
    {
        var height = Math.Clamp(crown.Z, feet.Z, feet.Z + _height);
        return Vector3.DistanceSquared(crown, feet with { Z = height }) <= _radiusSquared;
    }
}
