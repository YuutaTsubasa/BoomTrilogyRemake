using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[method: JsonConstructor]
public readonly record struct LevelStage(int Version, string Level, ArenaTerrain Terrain, ImmutableArray<LevelExit> Exits, ImmutableArray<LevelArrival> Arrivals)
{
    public const int SCHEMA = 1, LEVEL_START = 0;
    public const string ASSET_PREFIX = "rol.level.";

    public static LevelStage Read(Stream input)
    {
        var stage = JsonSerializer.Deserialize<LevelStage>(input, RoadDefinition.JSON);
        if (stage.Version != SCHEMA || string.IsNullOrWhiteSpace(stage.Level) || stage.Terrain == null || stage.Exits.IsDefault || stage.Arrivals.IsDefaultOrEmpty)
            throw new InvalidDataException("Invalid Wii U level stage or unsupported version.");

        return stage;
    }

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, RoadDefinition.JSON);

    public LevelArrival Arrival(int savepoint) => Arrivals.Where(arrival => arrival.Savepoint == savepoint).ToArray() is [var arrival]
        ? arrival : throw new InvalidDataException($"{Level} has no save point {savepoint}.");
}

public sealed class LevelRoam
{
    private const float PIT_DEPTH = 18f;
    public LevelStage Stage { get; }
    public LevelArrival Respawn { get; }
    public ArenaPlayer Player { get; private set; }
    public LevelExit? Exit { get; private set; }

    public LevelRoam(LevelStage stage, int savepoint)
    {
        Stage = stage;
        Respawn = stage.Arrival(savepoint);
        Player = new(Respawn.Spawn, Respawn.Heading);
    }

    public LevelExit? Step(ArenaInput input)
    {
        if (Exit != null)
            return Exit;

        var moved = Player.Move(input, Stage.Terrain);
        var fell = !moved.Grounded && moved.Feet.Z < Respawn.Spawn.Z - PIT_DEPTH && !Stage.Terrain.Height(moved.Feet, float.MinValue, moved.Feet.Z).HasValue;
        Player = fell ? new(Respawn.Spawn, Respawn.Heading) : moved;
        Exit = !fell && Stage.Exits.Where(exit => exit.Reached(moved.Feet)).ToArray() is [var reached, ..] ? reached : null;
        return Exit;
    }
}
