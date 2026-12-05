using System.Collections.Immutable;
using System.Numerics;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

internal readonly record struct CollisionBounds(Vector3 Minimum, Vector3 Maximum)
{
    public bool Touches(Vector3 low, Vector3 high) => low.X <= Maximum.X && high.X >= Minimum.X && low.Y <= Maximum.Y && high.Y >= Minimum.Y;
}

internal static class CryCollisionFaces
{
    private readonly record struct Placement(string Path, Matrix4x4 Transform);
    private const string TERRAIN = "terrain/terrain.dat", INDOOR = "terrain/indoor.dat", LEVEL = "%level%/";
    private const string NAME = "Name", GEOMETRY = "Geometry", CAMERA = "camera_blocker", SHADOW = "_shadow";
    private const int FIRST = 0, SECOND = 1, THIRD = 2, CORNERS = 3;
    private const float MIN_AREA_SQUARED = .0001f * .0001f;

    public static ImmutableArray<ArenaTriangle> Read(ArenaCookSource source, string prefix, CryMissionScene scene, IEnumerable<string> staticEntities,
        CollisionBounds? bounds = null)
    {
        var placed = CryTerrainBrushes.Read(source.Required(prefix + TERRAIN), source.Read(prefix + INDOOR))
            .Where(brush => bounds is not {} cut || brush.Minimum == brush.Maximum || cut.Touches(brush.Minimum, brush.Maximum))
            .Select(brush => new Placement(brush.Path, brush.Transform))
            .Concat(staticEntities.Select(name => scene.Entities.Where(entity => (string?)entity.Attribute(NAME) == name).ToArray() is [var node]
                && (string?)node.Attribute(GEOMETRY) is string path
                    ? new Placement(path, scene.World(node))
                    : throw new InvalidDataException($"Expected one static mission geometry named {name}.")));
        var models = new Dictionary<string, ImmutableArray<CryCollisionShape>>(StringComparer.OrdinalIgnoreCase);
        var climbs = new CryClimbableSlots(source.Read);
        return [.. placed.Where(item => !item.Path.Contains(CAMERA, StringComparison.OrdinalIgnoreCase) && !item.Path.Contains(SHADOW, StringComparison.OrdinalIgnoreCase))
            .SelectMany(item =>
            {
                var path = item.Path.Replace(LEVEL, prefix, StringComparison.OrdinalIgnoreCase);
                if (!RecipePath.IsEntry(path))
                    throw new InvalidDataException("Invalid collision model path.");

                if (!models.TryGetValue(path, out var shapes))
                    models[path] = shapes = CryCollisionModel.Read(source.Required(path));

                return shapes.SelectMany(shape => _Faces(shape, item.Transform, bounds, face => climbs.Climbable(path, shape, face)));
            }).DistinctBy(face => (face.A, face.B, face.C))];
    }

    private static IEnumerable<ArenaTriangle> _Faces(CryCollisionShape shape, Matrix4x4 world, CollisionBounds? bounds, Func<int, bool> climbable)
    {
        var v = shape.Vertices.Select(vertex => Vector3.Transform(vertex, world)).ToArray();
        return Enumerable.Range(FIRST, shape.Indices.Length / CORNERS).Select(i =>
        {
            var start = i * CORNERS;
            var (a, b, c) = (v[shape.Indices[start]], v[shape.Indices[start + SECOND]], v[shape.Indices[start + THIRD]]);
            var inside = bounds is not {} cut || cut.Touches(Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)));
            return inside && Vector3.Cross(b - a, c - a).LengthSquared() >= MIN_AREA_SQUARED ? new ArenaTriangle(a, b, c) { Climbable = climbable(i) } : null;
        }).OfType<ArenaTriangle>();
    }
}
