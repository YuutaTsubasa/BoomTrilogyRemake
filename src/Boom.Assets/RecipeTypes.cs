using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

internal enum Game { Rol, Sc, Fi }
internal enum AssetKind { Image, Sample, Texture, Camera, Particle, Hero, Scene, LevelIndex, CampaignMap, IgcActor, AdventurePerformance, ParticleTimeline, Character, OpeningStage, SoundEvent, LevelStage, AtlasLayout, TitleLayer, MovieCaptions, Movie, TitleMotion, TreasureIndex, LevelTargets, LocationNames, ObjectiveIndex, TextTable }
internal enum AssetFormat { Png, Wav, Mp3, Json, Xml, Glb, Mp4 }
internal enum ImageFilter { Nearest, Bilinear, Bicubic, Lanczos }

internal sealed class RecipeEnum<T> : JsonConverter<T> where T : struct, Enum
{
    private static readonly Dictionary<string, T> NAMES = Enum.GetValues<T>()
        .ToDictionary(Name, StringComparer.Ordinal);

    public static string Name(T value) => JsonNamingPolicy.KebabCaseLower.ConvertName(value.ToString());

    public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String || !NAMES.TryGetValue(reader.GetString()!, out var value))
            throw new JsonException($"Expected {typeof(T).Name} to be one of {string.Join(", ", NAMES.Keys)}.");

        return value;
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
        => writer.WriteStringValue(Name(value));
}
