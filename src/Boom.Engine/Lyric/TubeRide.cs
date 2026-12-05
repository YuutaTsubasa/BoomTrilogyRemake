using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct TubeRiding(int Tube, float Distance);

public readonly record struct TubeRide(string Name, ImmutableArray<CheckpointVolume> Entries, ImmutableArray<Vector3> Path, float Speed, bool JumpToEnter)
{
    private readonly record struct Segment(Vector3 From, Vector3 To, float Start)
    {
        public float Length => Vector3.Distance(From, To);
        public Vector3 Direction => Vector3.Normalize(To - From);
        public Vector3 At(float along) => Vector3.Lerp(From, To, Length > NONE ? Math.Clamp(along / Length, NONE, FULL) : NONE);
        public float Closest(Vector3 point) => Length > NONE ? Math.Clamp(Vector3.Dot(point - From, Direction), NONE, Length) : NONE;
    }

    public const float DEFAULT_SPEED = 30f, JUMP_ENTRY_RISE = .1f;
    private const int FIRST = 0, NEXT = 1;
    private const float NONE = 0f, FULL = 1f;

    public float Length => _Segments().Sum(segment => segment.Length);

    public bool Boards(Vector3 feet, float verticalSpeed) =>
        (!JumpToEnter || verticalSpeed >= JUMP_ENTRY_RISE) && !Entries.IsDefault && Entries.Any(entry => entry.Contains(feet));

    public float Closest(Vector3 point)
    {
        var (segment, along) = _Segments().Select(segment => (segment, along: segment.Closest(point)))
            .MinBy(hit => Vector3.DistanceSquared(hit.segment.At(hit.along), point));
        return segment.Start + along;
    }

    public Vector3 At(float distance) => _At(distance) is var (segment, along) ? segment.At(along) : Path[FIRST];

    public float Heading(float distance)
    {
        if (_At(distance) is not var (segment, _))
            return NONE;

        var direction = segment.Direction;
        return MathF.Atan2(direction.X, direction.Y);
    }

    private (Segment segment, float along)? _At(float distance)
    {
        if (_Segments().LastOrDefault(segment => segment.Start <= Math.Max(distance, NONE)) is not { Length: > NONE } segment)
            return null;

        return (segment, distance - segment.Start);
    }

    private Segment[] _Segments()
    {
        var path = Path;
        var lengths = Enumerable.Range(FIRST, path.Length - NEXT).Select(i => Vector3.Distance(path[i], path[i + NEXT])).ToArray();
        return [.. Enumerable.Range(FIRST, lengths.Length).Where(i => lengths[i] > NONE)
            .Select(i => new Segment(path[i], path[i + NEXT], lengths.Take(i).Sum()))];
    }
}
