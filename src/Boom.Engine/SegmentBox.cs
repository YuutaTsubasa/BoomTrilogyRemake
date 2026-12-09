using System.Numerics;

namespace Boom.Remake.Engine;

internal static class SegmentBox
{
    private const double START = 0d, END = 1d, NO_MOVEMENT = 0d;
    public static double Entry(Vector3 a, Vector3 b, Vector3 min, Vector3 max)
    {
        var enter = START;
        var exit = END;
        return Slab(a.X, (double)b.X - a.X, min.X, max.X) && Slab(a.Y, (double)b.Y - a.Y, min.Y, max.Y)
            && Slab(a.Z, (double)b.Z - a.Z, min.Z, max.Z) ? enter : double.PositiveInfinity;

        bool Slab(double origin, double step, double lo, double hi)
        {
            if (step == NO_MOVEMENT)
                return origin >= lo && origin <= hi;

            var start = (lo - origin) / step;
            var end = (hi - origin) / step;
            enter = Math.Max(enter, Math.Min(start, end));
            exit = Math.Min(exit, Math.Max(start, end));
            return enter <= exit;
        }
    }
}
