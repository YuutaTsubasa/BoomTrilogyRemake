using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[JsonSerializable(typeof(ArenaBattlePlan))]
[JsonSerializable(typeof(ArenaSpawnPlan))]
[JsonSerializable(typeof(ArenaTerrain))]
[JsonSerializable(typeof(ChaseCameraPlan))]
[JsonSerializable(typeof(ChaseFilmCue))]
[JsonSerializable(typeof(ChaseLaunchPad))]
[JsonSerializable(typeof(ChaseOpening))]
[JsonSerializable(typeof(ChaseRings))]
[JsonSerializable(typeof(ChaseSegment))]
[JsonSerializable(typeof(ChaseSegment.ISavedCase))]
[JsonSerializable(typeof(ChaseStoryState))]
[JsonSerializable(typeof(ChaseStoryState?))]
[JsonSerializable(typeof(LevelStage))]
[JsonSerializable(typeof(OpeningStage))]
[JsonSerializable(typeof(RoadDefinition))]
[JsonSerializable(typeof(float[]))]
[JsonSerializable(typeof(string[]))]
internal sealed partial class LyricJsonContext : JsonSerializerContext
{
    internal static readonly LyricJsonContext CONFIGURED = new(new JsonSerializerOptions(Lyric.RoadDefinition.JSON));
    internal static readonly LyricJsonContext STRICT = new(new JsonSerializerOptions(Lyric.RoadDefinition.JSON) { RespectNullableAnnotations = true });
}
