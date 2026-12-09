using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[method: JsonConstructor]
public readonly record struct PlanarTerrainEdge(Vector2 Start, Vector2 End, Vector2 Normal);

[method: JsonConstructor]
public readonly record struct PlanarBody(float Radius, float Height, float GroundSnap, float WalkableNormal);

public readonly record struct PlanarTerrainContact(Vector2 Feet, bool Grounded, bool HitWall, bool HitCeiling);

public sealed class PlanarTerrain(IEnumerable<PlanarTerrainEdge> edges)
{
    private const float STATIONARY = 0f;
    private readonly PlanarTerrainEdge[] _edges = edges.ToArray();

    public PlanarTerrainContact Move(Vector2 previous, Vector2 proposed, PlanarBody body, bool grounded)
    {
        var wall = _Wall(previous, proposed, body);
        var x = wall ?? proposed.X;
        if (proposed.Y > previous.Y)
        {
            var ceiling = _Ceiling(x, previous.Y + body.Height, proposed.Y + body.Height, body.WalkableNormal);
            return new(new(x, ceiling - body.Height ?? proposed.Y), false, wall.HasValue, ceiling.HasValue);
        }

        var snap = grounded ? body.GroundSnap : STATIONARY;
        var floor = _Floor(x, proposed.Y - snap, previous.Y + snap, body.WalkableNormal);
        return new(new(x, floor ?? proposed.Y), floor.HasValue, wall.HasValue, false);
    }

    private float? _Wall(Vector2 previous, Vector2 proposed, PlanarBody body)
    {
        var movement = proposed.X - previous.X;
        if (movement == STATIONARY)
            return null;

        var top = previous.Y + body.Height;
        var rightward = movement > STATIONARY;
        return _edges.Where(edge => MathF.Abs(edge.Normal.Y) < body.WalkableNormal && edge.Normal.X * movement < STATIONARY)
            .Select(edge => _WallContact(edge, previous.Y, top, body.Radius, rightward)).OfType<float>()
            .Where(x => _Between(x, previous.X, proposed.X)).OrderBy(x => MathF.Abs(x - previous.X)).Cast<float?>().FirstOrDefault();
    }

    private static float? _WallContact(PlanarTerrainEdge edge, float bottom, float top, float radius, bool rightward)
    {
        var low = MathF.Max(bottom, MathF.Min(edge.Start.Y, edge.End.Y));
        var high = MathF.Min(top, MathF.Max(edge.Start.Y, edge.End.Y));
        if (low >= high)
            return null;

        var a = _Interpolate(low, edge.Start.Y, edge.End.Y, edge.Start.X, edge.End.X);
        var b = _Interpolate(high, edge.Start.Y, edge.End.Y, edge.Start.X, edge.End.X);
        return rightward ? MathF.Min(a, b) - radius : MathF.Max(a, b) + radius;
    }

    private float? _Floor(float x, float low, float high, float walkable) => _Heights(x, low, high, edge => edge.Normal.Y >= walkable).Max();

    private float? _Ceiling(float x, float low, float high, float walkable) => _Heights(x, low, high, edge => edge.Normal.Y <= -walkable).Min();

    private IEnumerable<float?> _Heights(float x, float low, float high, Func<PlanarTerrainEdge, bool> facesProbe) =>
        _edges.Where(facesProbe).Where(edge => edge.Start.X != edge.End.X && _Between(x, edge.Start.X, edge.End.X))
            .Select(edge => _Interpolate(x, edge.Start.X, edge.End.X, edge.Start.Y, edge.End.Y))
            .Where(y => y >= low && y <= high).Cast<float?>();

    private static bool _Between(float value, float a, float b) => value >= MathF.Min(a, b) && value <= MathF.Max(a, b);

    private static float _Interpolate(float at, float a, float b, float low, float high) => low + (at - a) / (b - a) * (high - low);
}
