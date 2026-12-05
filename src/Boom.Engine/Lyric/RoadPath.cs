using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public sealed class RoadPath
{
    private readonly record struct Sample(float Distance, Vector3 Position, Quaternion Orientation);
    private readonly record struct CurvePoint(Vector3 Position, Vector3 Direction, float Bank);
    private const int FIRST = 0, NEXT = 1, MIN_STEPS = 2;
    private const float SPACING = .7f, MIN_DISTANCE = .0001f, MIN_DIRECTION_SQUARED = .0001f;
    private const float DEGREES_TO_RADIANS = MathF.PI / 180f;
    private readonly Sample[] _samples;
    private readonly float[] _distances;
    public float Length => _distances[^NEXT];

    public RoadPath(IEnumerable<RoadControlPoint> controls)
    {
        ArgumentNullException.ThrowIfNull(controls);
        var points = controls.ToArray();
        if (points.Length < MIN_STEPS || points.Any(p => !_Finite(p.Position) || !_Finite(p.Incoming)
            || !_Finite(p.Outgoing) || !float.IsFinite(p.BankDegrees)))
            throw new ArgumentException("A road requires at least two finite control points.", nameof(controls));

        var right = Vector3.UnitX;
        var samples = points.Zip(points.Skip(NEXT), _Curve).SelectMany(segment => segment)
            .Aggregate(new List<Sample>(), (result, sample) =>
            {
                right = _Append(result, sample, right);
                return result;
            });
        if (samples.Count < MIN_STEPS)
            throw new ArgumentException("The road has no measurable length.", nameof(controls));

        _samples = samples.ToArray();
        _distances = Array.ConvertAll(_samples, s => s.Distance);
    }

    private static Vector3 _Append(List<Sample> result, CurvePoint sample, Vector3 right)
    {
        if (sample.Direction.LengthSquared() < MIN_DIRECTION_SQUARED)
            return right;

        var previous = result.Count == FIRST ? default : result[^NEXT];
        var gap = result.Count == FIRST ? FIRST : Vector3.Distance(previous.Position, sample.Position);
        var distance = previous.Distance + gap;
        if (result.Count != FIRST && (gap < MIN_DISTANCE || distance <= previous.Distance))
            return right;

        var forward = Vector3.Normalize(sample.Direction);
        var side = Vector3.Cross(forward, Vector3.UnitZ);
        var turned = side.LengthSquared() > MIN_DIRECTION_SQUARED ? Vector3.Normalize(side)
            : Vector3.Normalize(right - Vector3.Dot(right, forward) * forward);
        var up = Vector3.Transform(Vector3.Cross(turned, forward), Quaternion.CreateFromAxisAngle(forward, sample.Bank));
        var orientation = Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateWorld(Vector3.Zero, -up, forward));
        result.Add(new(distance, sample.Position, Quaternion.Normalize(orientation)));
        return turned;
    }

    private static IEnumerable<CurvePoint> _Curve(RoadControlPoint a, RoadControlPoint b)
    {
        var extent = Vector3.Distance(a.Position, a.Outgoing) + Vector3.Distance(a.Outgoing, b.Incoming)
            + Vector3.Distance(b.Incoming, b.Position);
        var steps = Math.Max(MIN_STEPS, checked((int)MathF.Ceiling(extent / SPACING)));
        return Enumerable.Range(FIRST, checked(steps + NEXT)).Select(index =>
        {
            var t = (float)index / steps;
            var ab = Vector3.Lerp(a.Position, a.Outgoing, t);
            var bc = Vector3.Lerp(a.Outgoing, b.Incoming, t);
            var cd = Vector3.Lerp(b.Incoming, b.Position, t);
            var from = Vector3.Lerp(ab, bc, t);
            var to = Vector3.Lerp(bc, cd, t);
            var direction = to - from;
            if (direction.LengthSquared() < MIN_DIRECTION_SQUARED)
                direction = b.Position - a.Position;

            var bank = a.BankDegrees * DEGREES_TO_RADIANS;
            var turn = MathF.IEEERemainder(b.BankDegrees * DEGREES_TO_RADIANS - bank, MathF.Tau);
            return new CurvePoint(Vector3.Lerp(from, to, t), direction, bank + turn * t);
        });
    }

    public RoadFrame At(float distance)
    {
        if (!float.IsFinite(distance))
            throw new ArgumentOutOfRangeException(nameof(distance));

        var index = Array.BinarySearch(_distances, Math.Clamp(distance, FIRST, Length));
        if (index >= FIRST)
            return _Frame(_samples[index].Position, _samples[index].Orientation);

        var upper = -index - NEXT;
        var a = _samples[upper - NEXT];
        var b = _samples[upper];
        var t = (distance - a.Distance) / (b.Distance - a.Distance);
        return _Frame(Vector3.Lerp(a.Position, b.Position, t), Quaternion.Slerp(a.Orientation, b.Orientation, t));
    }

    public float NearestDistance(Vector3 feet)
    {
        if (!_Finite(feet))
            throw new ArgumentOutOfRangeException(nameof(feet));

        return _samples.MinBy(sample => Vector3.DistanceSquared(sample.Position, feet)).Distance;
    }

    private static RoadFrame _Frame(Vector3 position, Quaternion rotation) => new(position,
        Vector3.Transform(Vector3.UnitY, rotation), Vector3.Transform(Vector3.UnitZ, rotation));

    private static bool _Finite(Vector3 point) => float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z);
}
