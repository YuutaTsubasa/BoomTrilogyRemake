using System.Text.Json.Serialization;
using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class ArenaTerrainCook
{
    [method: JsonConstructor]
    private readonly record struct Recipe(string Level, string PrecedingMovie, float HorizontalRadius, ImmutableArray<string> StaticEntities);
    private readonly record struct Placement(string Path, Matrix4x4 Transform);
    private const string MISSION = "mission_mission0.xml", AREAS = "areasmission0.bai", TERRAIN = "terrain/terrain.dat", INDOOR = "terrain/indoor.dat";
    private const string LEVEL = "%level%/", LEVELS = "levels/", SEPARATOR = "/", NAME = "Name", GEOMETRY = "Geometry", CAMERA = "camera_blocker", SHADOW = "_shadow";
    private const int FIRST = 0, SECOND = 1, THIRD = 2, CORNERS = 3;
    private const float MIN_AREA_SQUARED = .0001f * .0001f, MARGIN = .34f;
    private static readonly JsonSerializerOptions JSON = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true };

    public static ArenaTerrain Read(string source, Stream recipeFile) => Read(new ArenaCookSource(source), recipeFile);

    internal static ArenaTerrain Read(ArenaCookSource source, Stream recipeFile)
    {
        var recipe = JsonSerializer.Deserialize<Recipe>(recipeFile, JSON);
        if (string.IsNullOrWhiteSpace(recipe.Level) || !RecipePath.IsFileName(recipe.Level) || string.IsNullOrWhiteSpace(recipe.PrecedingMovie)
            || !float.IsFinite(recipe.HorizontalRadius) || recipe.HorizontalRadius <= FIRST || recipe.StaticEntities.IsDefault
            || recipe.StaticEntities.Any(string.IsNullOrWhiteSpace) || recipe.StaticEntities.Distinct(StringComparer.Ordinal).Count() != recipe.StaticEntities.Length)
            throw new InvalidDataException("Invalid opening arena terrain recipe.");

        var prefix = LEVELS + recipe.Level + SEPARATOR;
        using var mission = new MemoryStream(source.Required(prefix + MISSION).ToArray(), false);
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        var film = CryChaseFilmImporter.Read(scene, recipe.PrecedingMovie);
        var center = film.Arrival?.Position ?? throw new InvalidDataException("The movie has no arena arrival.");
        var battle = CryBattleImporter.Read(scene, recipe.PrecedingMovie);
        var points = battle.Opening.Enemies.Concat(battle.Reinforcements.Enemies).Select(spawn => spawn.Id.Point);
        var leashes = CryLeashImporter.Read(source.Required(prefix + AREAS).ToArray(), points, scene);
        var brushes = CryTerrainBrushes.Read(source.Required(prefix + TERRAIN), source.Read(prefix + INDOOR));
        var min = center - new Vector3(recipe.HorizontalRadius + MARGIN);
        var max = center + new Vector3(recipe.HorizontalRadius + MARGIN);
        var placed = brushes.Where(brush => brush.Minimum == brush.Maximum || _Intersects(brush.Minimum, brush.Maximum, min, max))
            .Select(brush => new Placement(brush.Path, brush.Transform))
            .Concat(recipe.StaticEntities.Select(name =>
            {
                var objects = scene.Entities.Where(entity => (string?)entity.Attribute(NAME) == name).ToArray();
                if (objects is not [var node] || (string?)node.Attribute(GEOMETRY) is not string path)
                    throw new InvalidDataException($"Expected one static mission geometry named {name}.");

                return new Placement(path, scene.World(node));
            }));
        var models = new Dictionary<string, ImmutableArray<CryCollisionShape>>(StringComparer.OrdinalIgnoreCase);
        var climbs = new CryClimbableSlots(source.Read);
        var faces = placed.Where(item => !item.Path.Contains(CAMERA, StringComparison.OrdinalIgnoreCase) && !item.Path.Contains(SHADOW, StringComparison.OrdinalIgnoreCase))
            .SelectMany(item =>
            {
                var path = item.Path.Replace(LEVEL, prefix, StringComparison.OrdinalIgnoreCase);
                if (!RecipePath.IsEntry(path))
                    throw new InvalidDataException("Invalid collision model path.");

                if (!models.TryGetValue(path, out var shapes))
                    models[path] = shapes = CryCollisionModel.Read(source.Required(path));

                return shapes.SelectMany(shape => _Faces(shape, item.Transform, min, max, face => climbs.Climbable(path, shape, face)));
            }).DistinctBy(face => (face.A, face.B, face.C)).ToImmutableArray();
        return new(faces, leashes);
    }

    private static IEnumerable<ArenaTriangle> _Faces(CryCollisionShape shape, Matrix4x4 world, Vector3 min, Vector3 max, Func<int, bool> climbable)
    {
        var v = shape.Vertices.Select(vertex => Vector3.Transform(vertex, world)).ToArray();
        return Enumerable.Range(FIRST, shape.Indices.Length / CORNERS).Select(i =>
        {
            var start = i * CORNERS;
            var a = v[shape.Indices[start]];
            var b = v[shape.Indices[start + SECOND]];
            var c = v[shape.Indices[start + THIRD]];
            return _Intersects(Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)), min, max)
                && Vector3.Cross(b - a, c - a).LengthSquared() >= MIN_AREA_SQUARED ? new ArenaTriangle(a, b, c) { Climbable = climbable(i) } : null;
        }).OfType<ArenaTriangle>();
    }

    private static bool _Intersects(Vector3 low, Vector3 high, Vector3 min, Vector3 max) =>
        low.X <= max.X && high.X >= min.X && low.Y <= max.Y && high.Y >= min.Y;
}
