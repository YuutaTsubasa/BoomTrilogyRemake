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
    private const string MISSION = "mission_mission0.xml", AREAS = "areasmission0.bai";
    private const string LEVELS = "levels/", SEPARATOR = "/";
    private const int FIRST = 0;
    private const float MARGIN = .34f;
    private static readonly JsonSerializerOptions JSON = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true };

    private static bool _Named(Recipe recipe) =>
        !string.IsNullOrWhiteSpace(recipe.Level) && RecipePath.IsFileName(recipe.Level) && !string.IsNullOrWhiteSpace(recipe.PrecedingMovie);

    private static bool _Listed(ImmutableArray<string> entities) => !entities.IsDefault && !entities.Any(string.IsNullOrWhiteSpace)
        && entities.Distinct(StringComparer.Ordinal).Count() == entities.Length;

    public static ArenaTerrain Read(string source, Stream recipeFile) => Read(new ArenaCookSource(source), recipeFile);

    internal static ArenaTerrain Read(ArenaCookSource source, Stream recipeFile)
    {
        var recipe = JsonSerializer.Deserialize<Recipe>(recipeFile, JSON);
        if (!_Named(recipe) || !float.IsFinite(recipe.HorizontalRadius) || recipe.HorizontalRadius <= FIRST || !_Listed(recipe.StaticEntities))
            throw new InvalidDataException("Invalid opening arena terrain recipe.");

        var prefix = LEVELS + recipe.Level + SEPARATOR;
        using var mission = new MemoryStream(source.Required(prefix + MISSION).ToArray(), false);
        var scene = new CryMissionScene(CryMissionDocument.Read(mission));
        var film = CryChaseFilmImporter.Read(scene, recipe.PrecedingMovie);
        var center = film.Arrival?.Position ?? throw new InvalidDataException("The movie has no arena arrival.");
        var battle = CryBattleImporter.Read(scene, recipe.PrecedingMovie);
        var points = battle.Opening.Enemies.Concat(battle.Reinforcements.Enemies).Select(spawn => spawn.Id.Point);
        var leashes = CryLeashImporter.Read(source.Required(prefix + AREAS).ToArray(), points, scene);
        var reach = new Vector3(recipe.HorizontalRadius + MARGIN);
        var faces = CryCollisionFaces.Read(source, prefix, scene, recipe.StaticEntities, new CollisionBounds(center - reach, center + reach));
        return new(faces, leashes);
    }
}
