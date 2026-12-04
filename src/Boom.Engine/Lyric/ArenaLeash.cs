using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public sealed class ArenaLeash
{
    private readonly record struct Edge(Vector2 A, Vector2 Delta, float LengthSquared);
    private const float EMPTY = 0f, FULL = 1f;
    private const int NEXT = 1, POLYGON = 3;
    private readonly Edge[] _edges;
    public int SpawnPoint { get; }
    public ImmutableArray<Vector3> Vertices { get; }

    public ArenaLeash(int spawnPoint, ImmutableArray<Vector3> vertices)
    {
        if (vertices.IsDefaultOrEmpty || vertices.Length < POLYGON || vertices.Any(p => !float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)))
            throw new InvalidDataException("Expected a finite closed arena leash polygon.");

        SpawnPoint = spawnPoint;
        Vertices = vertices;
        var points = vertices.Select(p => new Vector2(p.X, p.Y)).ToArray();
        _edges = points.Zip(points.Skip(NEXT).Append(points.First()), (a, b) => new Edge(a, b - a, Vector2.DistanceSquared(a, b)))
            .Where(edge => edge.LengthSquared > EMPTY).ToArray();
        if (_edges.Length < POLYGON || _edges.Any(edge => !float.IsFinite(edge.LengthSquared)))
            throw new InvalidDataException("Invalid arena leash edges.");
    }

    internal Vector2 Clamp(Vector2 target)
    {
        var inside = false;
        var nearest = target;
        var distance = float.PositiveInfinity;
        Array.ForEach(_edges, edge =>
        {
            var relative = target - edge.A;
            if ((edge.A.Y > target.Y) != (edge.A.Y + edge.Delta.Y > target.Y) && relative.X < edge.Delta.X * relative.Y / edge.Delta.Y)
                inside = !inside;
            var fraction = Math.Clamp(Vector2.Dot(relative, edge.Delta) / edge.LengthSquared, EMPTY, FULL);
            var point = edge.A + edge.Delta * fraction;
            var squared = Vector2.DistanceSquared(target, point);
            if (squared < distance)
            {
                distance = squared;
                nearest = point;
            }
        });
        return inside ? target : nearest;
    }
}
