using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[method: JsonConstructor]
public readonly record struct PlanarFloorSpring(Vector2 Center, float Depth, float Radius, Vector2 Velocity,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PlanarSpringPath? Path = null)
{
    private const float BODY_OFFSET = .65f, ZERO = 0f, END = 1f;

    internal float Entry(Vector2 before, Vector2 after, float depth)
    {
        var from = new Vector3(before.X - Center.X, before.Y + BODY_OFFSET - Center.Y, depth - Depth);
        var distance = from.LengthSquared() - Radius * Radius;
        if (distance <= ZERO)
            return ZERO;

        var delta = after - before;
        var along = Vector2.Dot(new(from.X, from.Y), delta);
        var length = delta.LengthSquared();
        var discriminant = along * along - length * distance;
        if (along >= ZERO || discriminant < ZERO)
            return float.PositiveInfinity;

        var entry = distance / (-along + MathF.Sqrt(discriminant));
        return entry <= END ? entry : float.PositiveInfinity;
    }
}
