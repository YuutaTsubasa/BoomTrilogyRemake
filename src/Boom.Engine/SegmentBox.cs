using System.Numerics;

namespace Boom.Remake.Engine;

internal static class SegmentBox
{
    private const float START = 0f, END = 1f, PARALLEL = .00001f;
    public static float Entry(Vector3 a, Vector3 b, Vector3 min, Vector3 max)
    {
        var delta = b - a;
        var enter = START;
        var exit = END;
        return Slab(a.X, delta.X, min.X, max.X) && Slab(a.Y, delta.Y, min.Y, max.Y)
            && Slab(a.Z, delta.Z, min.Z, max.Z) ? enter : float.PositiveInfinity;

        bool Slab(float origin, float step, float lo, float hi)
        {
            if (Math.Abs(step) < PARALLEL)
                return origin >= lo && origin <= hi;

            var start = (lo - origin) / step;
            var end = (hi - origin) / step;
            enter = Math.Max(enter, Math.Min(start, end));
            exit = Math.Min(exit, Math.Max(start, end));
            return enter <= exit;
        }
    }
}
