using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

public sealed class ArenaTriangle
{
    private const float EDGE_TOLERANCE = .0001f, WALKABLE = .52f, WALL_RADIUS = .34f;
    private const float RAY_END = 1f, KNEES = .55f, CHEST = 1f, HEAD = 1.45f, LEVEL = 0f;
    private static readonly float[] BODY = [KNEES, CHEST, HEAD];
    public Vector3 A { get; }
    public Vector3 B { get; }
    public Vector3 C { get; }
    internal Vector3 Min { get; }
    internal Vector3 Max { get; }
    internal Vector3 Normal { get; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Climbable { get; init; }
    internal bool Wall => MathF.Abs(Normal.Z) < WALKABLE;

    [JsonConstructor]
    public ArenaTriangle(Vector3 a, Vector3 b, Vector3 c)
    {
        var normal = Vector3.Cross(b - a, c - a);
        if (!float.IsFinite(normal.LengthSquared()) || normal.LengthSquared() < EDGE_TOLERANCE * EDGE_TOLERANCE)
            throw new InvalidDataException("Expected a finite collision triangle with nonzero area.");

        A = a;
        B = b;
        C = c;
        Normal = Vector3.Normalize(normal);
        Min = Vector3.Min(a, Vector3.Min(b, c)) - new Vector3(WALL_RADIUS);
        Max = Vector3.Max(a, Vector3.Max(b, c)) + new Vector3(WALL_RADIUS);
    }

    internal float? Elevation(Vector3 feet, float min, float max, bool ceiling)
    {
        if ((ceiling ? -Normal.Z : Normal.Z) < WALKABLE)
            return null;

        var height = A.Z - ((feet.X - A.X) * Normal.X + (feet.Y - A.Y) * Normal.Y) / Normal.Z;
        return height >= min && height <= max && _Contains(feet with { Z = height }) ? height : null;
    }

    internal Vector3 Slide(Vector3 start, Vector3 end, float height)
    {
        if (MathF.Abs(Normal.Z) >= WALKABLE)
            return end;

        var planar = Normal with { Z = LEVEL };
        var length = planar.Length();
        var direction = planar / length;
        return BODY.Aggregate(end, (next, offset) =>
        {
            var body = Math.Min(offset, height) * Vector3.UnitZ;
            var target = next + body;
            var before = Vector3.Dot(start + body - A, Normal) / length;
            var after = Vector3.Dot(target - A, Normal) / length;
            return before < -WALL_RADIUS || after >= WALL_RADIUS || after >= before || !_Contains(target - direction * after)
                ? next : next + direction * (WALL_RADIUS - after);
        });
    }

    internal float? Hit(Vector3 origin, Vector3 ray)
    {
        var along = Vector3.Dot(ray, Normal);
        if (MathF.Abs(along) < EDGE_TOLERANCE)
            return null;

        var distance = Vector3.Dot(A - origin, Normal) / along;
        return distance >= LEVEL && distance <= RAY_END && _Contains(origin + ray * distance) ? distance : null;
    }

    private bool _Contains(Vector3 point) => _Side(A, B, point) && _Side(B, C, point) && _Side(C, A, point);
    private bool _Side(Vector3 a, Vector3 b, Vector3 p) => Vector3.Dot(Vector3.Cross(b - a, p - a), Normal) >= -EDGE_TOLERANCE;
}
