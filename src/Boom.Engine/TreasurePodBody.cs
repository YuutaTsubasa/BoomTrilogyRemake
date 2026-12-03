using System.Numerics;

namespace Boom.Remake.Engine;

public readonly record struct TreasurePodImpact(string Name, long RevealUntil, bool Rebound);

public sealed record TreasurePodBody(string Name, HandheldObstacleBounds Bounds, Vector3 Target, int RevealTicks)
{
    public static TreasurePodBody Place(string name, HandheldObstacleBounds localShell, Vector3 localTarget, Matrix4x4 world, int revealTicks) =>
        new(name, localShell.Transform(world), Vector3.Transform(localTarget, world), revealTicks);

    public bool IsIntactOnPlane(float depth, IReadOnlySet<string> collected) =>
        !collected.Contains(Name) && Bounds.OnPlane(depth);

    public bool IsSolid(float depth, string? homing, IReadOnlySet<string> collected) =>
        homing != Name && IsIntactOnPlane(depth, collected);

    public TreasurePodImpact? Hit(Vector3 feet, float reach, bool strike, string? homing, long tick, IReadOnlySet<string> collected)
    {
        var targeted = homing == Name;
        if ((!strike && !targeted) || collected.Contains(Name) || !Bounds.Touches(feet, reach))
            return null;

        return new(Name, checked(tick + RevealTicks), targeted);
    }
}
