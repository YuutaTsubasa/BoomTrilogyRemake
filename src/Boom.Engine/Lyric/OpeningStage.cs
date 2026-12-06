using System.Text.Json.Serialization;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Boom.Remake.Engine.Lyric;

[method: JsonConstructor]
public readonly record struct OpeningStage(int Version, ChaseOpening Opening, RoadDefinition FirstRoad, ChaseLaunchPad LaunchPad,
    RoadDefinition SecondRoad, ImmutableArray<ChaseFilmCue> Films, ChaseRings Rings, ArenaBattlePlan Battle, ArenaTerrain Terrain,
    ImmutableArray<ChaseTip> Tips, ImmutableArray<ChaseSequence> Sequences,
    ImmutableArray<LevelCheckpoint> Checkpoints = default, ImmutableArray<LevelCrown> Crowns = default,
    ImmutableArray<TubeRide> TubeRides = default, ChaseCameraPlan? Camera = null, ImmutableArray<ChaseBoostPad> BoostPads = default)
{
    public const string ASSET_ID = "rol.opening.lyrics-tomb";
    public const int SCHEMA = 1;
    public ImmutableArray<LevelCheckpoint> Checkpoints { get; init; } = Checkpoints.IsDefault ? [] : Checkpoints;
    public ImmutableArray<LevelCrown> Crowns { get; init; } = Crowns.IsDefault ? [] : Crowns;
    public ImmutableArray<TubeRide> TubeRides { get; init; } = TubeRides.IsDefault ? [] : TubeRides;
    public ImmutableArray<ChaseBoostPad> BoostPads { get; init; } = BoostPads.IsDefault ? [] : BoostPads;
    private static readonly JsonSerializerOptions JSON = new(RoadDefinition.JSON) { RespectNullableAnnotations = true };

    public static OpeningStage Read(Stream input)
    {
        var node = JsonNode.Parse(input) as JsonObject ?? throw new InvalidDataException("Missing Wii U opening stage.");
        node.TryAdd(JsonNamingPolicy.CamelCase.ConvertName(nameof(Tips)), new JsonArray());
        node.TryAdd(JsonNamingPolicy.CamelCase.ConvertName(nameof(Sequences)), new JsonArray());
        var stage = node.Deserialize<OpeningStage>(JSON);
        if (stage.Version != SCHEMA || stage.Films.IsDefaultOrEmpty || stage.Films.Any(f => f == null) || stage.Tips.IsDefault
            || stage.Tips.Any(tip => !tip.Valid) || stage.Sequences.IsDefault || stage.Sequences.Any(sequence => !sequence.Valid))
            throw new InvalidDataException("Invalid Wii U opening stage or unsupported version.");

        return stage;
    }

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, JSON);

    public ChaseStory Begin(ChaseStoryState? saved = null) => new(Opening,
        new(Opening, FirstRoad, LaunchPad, SecondRoad, saved?.Rider, BoostPads), Films, saved, Rings, Camera, Tips, Sequences);

    public ArenaSession EnterArena(ChaseStory story) => ArenaSession.FromChase(story, Battle, Checkpoints, Crowns, TubeRides);
}
