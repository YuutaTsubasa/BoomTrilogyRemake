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
    private const string STREAM = ".wiiu.stream", MISSION = "mission_mission0.xml";
    private const string LEVELS = "levels/", SEPARATOR = "/";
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
        var faces = CryCollisionFaces.Read(source, prefix, scene, recipe.StaticEntities);
        var exits = CryLevelExitImporter.Read(new MemoryStream(mission, false));
        var arrivals = CryLevelExitImporter.Arrivals(new MemoryStream(mission, false));
        if (arrivals.IsDefaultOrEmpty)
            throw new InvalidDataException($"{recipe.Level} has no numbered checkpoint or spawn point to arrive at.");

        var rings = CryChaseRingImporter.Level(new MemoryStream(mission, false));
        var crowns = CryCrownImporter.Read(new MemoryStream(mission, false));
        return new(LevelStage.SCHEMA, recipe.Level, new(faces, []), exits, arrivals, rings, crowns);
    }
}
