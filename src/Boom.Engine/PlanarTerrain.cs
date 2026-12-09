using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[method: JsonConstructor]
public readonly record struct PlanarTerrainEdge(Vector2 Start, Vector2 End, Vector2 Normal);

[method: JsonConstructor]
public readonly record struct PlanarCollisionLayer(Vector2 Min, Vector2 Max, float MinDepth, float MaxDepth, ImmutableArray<PlanarTerrainEdge> Edges)
{
    internal double Distance(Vector2 point, float depth) => Math.Abs((double)point.X - Math.Clamp(point.X, Min.X, Max.X))
        + Math.Abs((double)point.Y - Math.Clamp(point.Y, Min.Y, Max.Y)) + Math.Abs((double)depth - Math.Clamp(depth, MinDepth, MaxDepth));
}

[method: JsonConstructor]
public readonly record struct PlanarBody(float Radius, float Height, float GroundSnap, float WalkableNormal);

public readonly record struct PlanarTerrainContact(Vector2 Feet, bool Grounded, bool HitWall, bool HitCeiling);

public sealed class PlanarTerrain(IEnumerable<PlanarTerrainEdge> edges)
{
    private const float STATIONARY = 0f;
    private readonly ImmutableArray<PlanarTerrainEdge> _edges = [.. edges];
    private readonly ImmutableArray<PlanarCollisionLayer> _layers;
    private readonly float _depth;

    public PlanarTerrain(IEnumerable<PlanarTerrainEdge> edges, ImmutableArray<PlanarCollisionLayer> layers, float depth) : this(edges)
    {
        _layers = layers;
        _depth = depth;
    }

    public ImmutableArray<PlanarTerrainEdge> EdgesAt(Vector2 position)
    {
        if (_layers.IsDefaultOrEmpty)
            return _edges;

        return _layers.MinBy(layer => layer.Distance(position, _depth)).Edges;
    }

    public PlanarTerrainContact Move(Vector2 previous, Vector2 proposed, PlanarBody body, bool grounded)
    {
        var wall = _Wall(previous, proposed, body);
        var x = wall ?? proposed.X;
        var active = EdgesAt(new(x, previous.Y));
        if (proposed.Y > previous.Y)
        {
            var ceiling = _Ceiling(active, x, previous.Y + body.Height, proposed.Y + body.Height, body.WalkableNormal);
            return new(new(x, ceiling - body.Height ?? proposed.Y), false, wall.HasValue, ceiling.HasValue);
        }

        var snap = grounded ? body.GroundSnap : STATIONARY;
        var floor = _Floor(active, x, proposed.Y - snap, previous.Y + snap, body.WalkableNormal);
        return new(new(x, floor ?? proposed.Y), floor.HasValue, wall.HasValue, false);
    }

    private float? _Wall(Vector2 previous, Vector2 proposed, PlanarBody body)
    {
        var movement = proposed.X - previous.X;
        if (movement == STATIONARY)
            return null;

        var rightward = movement > STATIONARY;
        var hits = _layers.IsDefaultOrEmpty ? _WallHits(_edges, previous, proposed, body)
            : _layers.SelectMany(layer => _WallHits(layer.Edges, previous, proposed, body)
                .Where(hit => _ActiveWallLayer(layer, hit, previous.Y, body.Radius, rightward)));
        return hits.OrderBy(x => MathF.Abs(x - previous.X)).Cast<float?>().FirstOrDefault();
    }

    private bool _ActiveWallLayer(PlanarCollisionLayer layer, float hit, float y, float radius, bool rightward)
    {
        var surface = rightward ? hit + radius : hit - radius;
        return EdgesAt(new(surface, y)) == layer.Edges;
    }

    private static IEnumerable<float> _WallHits(ImmutableArray<PlanarTerrainEdge> active, Vector2 previous, Vector2 proposed, PlanarBody body)
    {
        var movement = proposed.X - previous.X;
        var top = previous.Y + body.Height;
        var rightward = movement > STATIONARY;
        return active.Where(edge => MathF.Abs(edge.Normal.Y) < body.WalkableNormal && edge.Normal.X * movement < STATIONARY)
            .Select(edge => _WallContact(edge, previous.Y, top, body.Radius, rightward)).OfType<float>()
            .Where(x => _Between(x, previous.X, proposed.X));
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

    private static float? _Floor(ImmutableArray<PlanarTerrainEdge> active, float x, float low, float high, float walkable) =>
        _Heights(active, x, low, high, edge => edge.Normal.Y >= walkable).Max();

    private static float? _Ceiling(ImmutableArray<PlanarTerrainEdge> active, float x, float low, float high, float walkable) =>
        _Heights(active, x, low, high, edge => edge.Normal.Y <= -walkable).Min();

    private static IEnumerable<float?> _Heights(ImmutableArray<PlanarTerrainEdge> active, float x, float low, float high, Func<PlanarTerrainEdge, bool> facesProbe) =>
        active.Where(facesProbe).Where(edge => edge.Start.X != edge.End.X && _Between(x, edge.Start.X, edge.End.X))
            .Select(edge => _Interpolate(x, edge.Start.X, edge.End.X, edge.Start.Y, edge.End.Y))
            .Where(y => y >= low && y <= high).Cast<float?>();

    private static bool _Between(float value, float a, float b) => value >= MathF.Min(a, b) && value <= MathF.Max(a, b);

    private static float _Interpolate(float at, float a, float b, float low, float high) => low + (at - a) / (b - a) * (high - low);
}
