using System.Numerics;

namespace Boom.Remake.Engine;

public readonly record struct HandheldObstacleBounds(Vector3 Min, Vector3 Max)
{
    public const float PLAYER_HEIGHT = 1.7f;
    private const float PLANE_MARGIN = 3f, HALF = 0.5f;

    public HandheldObstacleBounds Transform(Matrix4x4 matrix)
    {
        var center = Vector3.Transform((Min + Max) * HALF, matrix);
        var size = (Max - Min) * HALF;
        var radius = size.X * Vector3.Abs(Vector3.TransformNormal(Vector3.UnitX, matrix))
            + size.Y * Vector3.Abs(Vector3.TransformNormal(Vector3.UnitY, matrix))
            + size.Z * Vector3.Abs(Vector3.TransformNormal(Vector3.UnitZ, matrix));
        return new(center - radius, center + radius);
    }

    public bool OnPlane(float depth) => depth >= Min.Z - PLANE_MARGIN && depth <= Max.Z + PLANE_MARGIN;

    public bool Touches(Vector3 feet, float reach) => OnPlane(feet.Z)
        && feet.X >= Min.X - reach && feet.X <= Max.X + reach
        && feet.Y <= Max.Y + reach && feet.Y + PLAYER_HEIGHT >= Min.Y - reach;
}
