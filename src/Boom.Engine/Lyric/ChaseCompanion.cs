using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct ChaseCompanionPlace(Vector3 Feet, float Heading);

public sealed class ChaseCompanion
{
    public const float GAP = 3, LANE = .7f, TELEPORT = 8;
    private const float STILL = 1e-6f, NONE = 0;
    private const int NEWEST = 0, NEXT = 1, KEEP = 2;
    private readonly List<Vector3> _trail = [];

    public float Gap { get; }
    public float Lane { get; }

    public static ChaseCompanion Following() => new(GAP, LANE);

    public ChaseCompanion(float gap, float lane)
    {
        if (!float.IsFinite(gap) || gap <= NONE || !float.IsFinite(lane))
            throw new ArgumentOutOfRangeException(nameof(gap), "The companion needs a positive gap and a finite lane.");

        Gap = gap;
        Lane = lane;
    }

    public void Reset() => _trail.Clear();

    public void Record(Vector3 leader)
    {
        if (_trail.Count > NEWEST && Vector3.Distance(_trail[^NEXT], leader) > TELEPORT)
            _trail.Clear();

        if (_trail.Count > NEWEST && Vector3.DistanceSquared(_trail[^NEXT], leader) <= STILL)
            return;

        _trail.Add(leader);
        var newest = Enumerable.Reverse(_trail).ToArray();
        var lengths = _Lengths(newest);
        var needed = Array.FindIndex(lengths, length => length >= Gap);
        if (needed < NEWEST || newest.Length <= needed + KEEP)
            return;

        _trail.RemoveRange(NEWEST, newest.Length - needed - KEEP);
    }

    public ChaseCompanionPlace? Place(Vector3 forward)
    {
        if (_trail.Count == NEWEST)
            return null;

        var newest = Enumerable.Reverse(_trail).ToArray();
        var lengths = _Lengths(newest);
        var segment = Array.FindIndex(lengths, length => length >= Gap);
        var (point, direction) = segment > NEWEST
            ? _Along(newest[segment - NEXT], newest[segment], Gap - lengths[segment - NEXT])
            : _Beyond(newest, lengths[^NEXT], forward);
        var right = Vector3.Normalize(Vector3.Cross(direction, Vector3.UnitZ));
        return new(point + right * Lane, MathF.Atan2(direction.X, direction.Y));
    }

    private static float[] _Lengths(Vector3[] newest) => newest.Select((point, i) => i == NEWEST ? NONE : Vector3.Distance(newest[i - NEXT], point))
        .Aggregate(new List<float>(), (sums, step) =>
        {
            sums.Add((sums.Count == NEWEST ? NONE : sums[^NEXT]) + step);
            return sums;
        }).ToArray();

    private static (Vector3 Point, Vector3 Direction) _Along(Vector3 ahead, Vector3 behind, float back)
    {
        var direction = Vector3.Normalize(ahead - behind);
        return (ahead - direction * back, _Flat(direction));
    }

    private (Vector3 Point, Vector3 Direction) _Beyond(Vector3[] newest, float walked, Vector3 forward)
    {
        var direction = newest.Length > NEXT ? Vector3.Normalize(newest[^KEEP] - newest[^NEXT]) : forward;
        return (newest[^NEXT] - _Flat(direction) * (Gap - walked), _Flat(direction));
    }

    private static Vector3 _Flat(Vector3 direction)
    {
        var flat = direction with { Z = NONE };
        return flat.LengthSquared() > STILL ? Vector3.Normalize(flat) : Vector3.UnitY;
    }
}
