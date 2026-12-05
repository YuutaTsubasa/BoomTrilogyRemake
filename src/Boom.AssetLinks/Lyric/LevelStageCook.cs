using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Assets.Lyric;

public static class LevelStageCook
{
    [method: JsonConstructor]
    private readonly record struct Recipe(string Level, ImmutableArray<string> StaticEntities);
    private readonly record struct Placement(string Path, Matrix4x4 Transform);
    private const string STREAM = ".wiiu.stream", MISSION = "mission_mission0.xml", TERRAIN = "terrain/terrain.dat", INDOOR = "terrain/indoor.dat";
    private const string LEVEL = "%level%/", LEVELS = "levels/", SEPARATOR = "/", NAME = "Name", GEOMETRY = "Geometry", CAMERA = "camera_blocker", SHADOW = "_shadow";
    private const int FIRST = 0, SECOND = 1, THIRD = 2, CORNERS = 3;
    private const float MIN_AREA_SQUARED = .0001f * .0001f;
    private static readonly JsonSerializerOptions JSON = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true };

    public static LevelStage Read(string levelArchive, Stream recipeFile) => Read(new ArenaCookSource(levelArchive), recipeFile);

    public static LevelStage Read(Stream assetLink, Func<string, ReadOnlyMemory<byte>> readDiscFile)
    {
        var link = JsonSerializer.Deserialize<AssetLink>(assetLink, AssetLink.JSON);
        link.Validate();
        if (link.Kind != AssetKind.LevelStage)
            throw new InvalidDataException($"Expected a Wii U level stage recipe: {link.Id}.");

        var level = Path.GetFileName(link.Source)[..^STREAM.Length];
        if (link.Id != LevelStage.AssetId(level))
            throw new InvalidDataException($"The level stage for {level} must be named {LevelStage.AssetId(level)}.");

        return _Read(new ArenaCookSource(readDiscFile(link.Source)), new(level, []));
    }

    internal static LevelStage Read(ArenaCookSource source, Stream recipeFile) => _Read(source, JsonSerializer.Deserialize<Recipe>(recipeFile, JSON));

    private static LevelStage _Read(ArenaCookSource source, Recipe recipe)
    {
        if (string.IsNullOrWhiteSpace(recipe.Level) || !RecipePath.IsFileName(recipe.Level) || recipe.StaticEntities.IsDefault
            || recipe.StaticEntities.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("Invalid level stage recipe.");

        var prefix = LEVELS + recipe.Level + SEPARATOR;
        var mission = source.Required(prefix + MISSION).ToArray();
        var scene = new CryMissionScene(CryMissionDocument.Read(new MemoryStream(mission, false)));
        var placed = CryTerrainBrushes.Read(source.Required(prefix + TERRAIN), source.Read(prefix + INDOOR))
            .Select(brush => new Placement(brush.Path, brush.Transform))
            .Concat(recipe.StaticEntities.Select(name => scene.Entities.Where(entity => (string?)entity.Attribute(NAME) == name).ToArray() is [var node]
                && (string?)node.Attribute(GEOMETRY) is string path ? new Placement(path, scene.World(node))
                : throw new InvalidDataException($"Expected one static mission geometry named {name}.")));
        var models = new Dictionary<string, ImmutableArray<CryCollisionShape>>(StringComparer.OrdinalIgnoreCase);
        var faces = placed.Where(item => !item.Path.Contains(CAMERA, StringComparison.OrdinalIgnoreCase) && !item.Path.Contains(SHADOW, StringComparison.OrdinalIgnoreCase))
            .SelectMany(item =>
            {
                var path = item.Path.Replace(LEVEL, prefix, StringComparison.OrdinalIgnoreCase);
                if (!RecipePath.IsEntry(path))
                    throw new InvalidDataException("Invalid collision model path.");

                if (!models.TryGetValue(path, out var shapes))
                    models[path] = shapes = CryCollisionModel.Read(source.Required(path));

                return shapes.SelectMany(shape => _Faces(shape, item.Transform));
            }).DistinctBy(face => (face.A, face.B, face.C)).ToImmutableArray();
        var exits = CryLevelExitImporter.Read(new MemoryStream(mission, false));
        var arrivals = CryLevelExitImporter.Arrivals(new MemoryStream(mission, false));
        if (arrivals.IsDefaultOrEmpty)
            throw new InvalidDataException($"{recipe.Level} has no numbered checkpoint or spawn point to arrive at.");

        var rings = CryChaseRingImporter.Level(new MemoryStream(mission, false));
        return new(LevelStage.SCHEMA, recipe.Level, new(faces, []), exits, arrivals, rings);
    }

    private static IEnumerable<ArenaTriangle> _Faces(CryCollisionShape shape, Matrix4x4 world)
    {
        var v = shape.Vertices.Select(vertex => Vector3.Transform(vertex, world)).ToArray();
        return Enumerable.Range(FIRST, shape.Indices.Length / CORNERS).Select(i =>
        {
            var start = i * CORNERS;
            var (a, b, c) = (v[shape.Indices[start]], v[shape.Indices[start + SECOND]], v[shape.Indices[start + THIRD]]);
            return Vector3.Cross(b - a, c - a).LengthSquared() >= MIN_AREA_SQUARED ? new ArenaTriangle(a, b, c) : null;
        }).OfType<ArenaTriangle>();
    }
}
