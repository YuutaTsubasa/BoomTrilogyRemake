using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[method: JsonConstructor]
public readonly record struct PlanarTriggerBounds(Vector2 Min, Vector2 Max)
{
    private const float PLANE = 0f;

    internal PlanarTriggerHit? Entry(Vector2 previous, Vector2 resolved)
    {
        var corner = new Vector2(resolved.X, previous.Y);
        var horizontal = _Entry(previous, corner);
        if (double.IsFinite(horizontal))
            return new(false, horizontal);

        var vertical = _Entry(corner, resolved);
        return double.IsFinite(vertical) ? new(true, vertical) : null;
    }

    private double _Entry(Vector2 start, Vector2 end) =>
        SegmentBox.Entry(new(start, PLANE), new(end, PLANE), new(Min, PLANE), new(Max, PLANE));

    internal PlanarTriggerBounds Around(PlanarBody body) =>
        new(Min - new Vector2(body.Radius, body.Height), Max + new Vector2(body.Radius, PLANE));
}

internal readonly record struct PlanarTriggerHit(bool Vertical, double Fraction) : IComparable<PlanarTriggerHit>
{
    private const int SAME_POSITION = 0;
    public int CompareTo(PlanarTriggerHit other) =>
        Vertical == other.Vertical ? Fraction.CompareTo(other.Fraction) : Vertical.CompareTo(other.Vertical);

    public bool AtOrBefore(PlanarTriggerHit other) => CompareTo(other) <= SAME_POSITION;

    public Vector2 Position(Vector2 before, Vector2 after)
    {
        var corner = new Vector2(after.X, before.Y);
        return Vertical ? Vector2.Lerp(corner, after, (float)Fraction) : Vector2.Lerp(before, corner, (float)Fraction);
    }
}
