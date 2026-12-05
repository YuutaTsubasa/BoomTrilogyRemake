using System.Numerics;

namespace Boom.Remake.Engine;

public static class Finite
{
    public static bool Point(Vector3 point) => float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z);

    public static bool Points(params Vector3[] points) => points.All(Point);
}
