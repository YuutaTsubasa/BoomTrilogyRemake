using System.Numerics;
using System.Xml.Linq;

namespace Boom.Remake.Engine;

public sealed class LyricCrownPickup
{
    private const float ZERO = 0f;
    private const string KIND = "BRBCrown", PROPERTIES = "Properties", ENABLED = "b_collectible", DISABLED = "0", STAT = "s_stat";
    private readonly float _height, _radiusSquared;

    public LyricCrownPickup(float height, float radius)
    {
        if (!float.IsFinite(height) || height < ZERO)
            throw new ArgumentOutOfRangeException(nameof(height));

        if (!float.IsFinite(radius) || radius < ZERO)
            throw new ArgumentOutOfRangeException(nameof(radius));

        (_height, _radiusSquared) = (height, radius * radius);
    }

    public static string? StatOf(string kind, XElement definition)
    {
        var properties = definition.Element(PROPERTIES);
        return kind == KIND && (string?)properties?.Attribute(ENABLED) != DISABLED ? (string?)properties?.Attribute(STAT) : null;
    }

    public bool Touches(Vector3 feet, Vector3 crown)
    {
        var height = Math.Clamp(crown.Z, feet.Z, feet.Z + _height);
        return Vector3.DistanceSquared(crown, feet with { Z = height }) <= _radiusSquared;
    }
}
