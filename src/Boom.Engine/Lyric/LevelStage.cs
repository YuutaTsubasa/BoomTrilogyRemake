using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine.Lyric;

[method: JsonConstructor]
public readonly record struct LevelStage(int Version, string Level, ArenaTerrain Terrain, ImmutableArray<LevelExit> Exits, ImmutableArray<LevelArrival> Arrivals, ChaseRings Rings,
    ImmutableArray<LevelCrown> Crowns = default)
{
    public const int SCHEMA = 2, LEVEL_START = 0;
    public const string ASSET_PREFIX = "rol.level.";
    private const char UNDERSCORE = '_', HYPHEN = '-';
    public ImmutableArray<LevelCrown> Crowns { get; init; } = Crowns.IsDefault ? [] : Crowns;

    public static string AssetId(string level) => ASSET_PREFIX + level.ToLowerInvariant().Replace(UNDERSCORE, HYPHEN);

    public static LevelStage Read(Stream input)
    {
        var stage = JsonSerializer.Deserialize<LevelStage>(input, RoadDefinition.JSON);
        if (stage.Version != SCHEMA || string.IsNullOrWhiteSpace(stage.Level) || stage.Terrain == null || stage.Rings == null || stage.Exits.IsDefault || stage.Arrivals.IsDefaultOrEmpty)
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
    public const int NO_RINGS = 0, MAX_RINGS = 999_999;
    public LevelStage Stage { get; }
    public int Rings { get; private set; }
    public ImmutableSortedSet<string> Collected { get; private set; } = ImmutableSortedSet.Create<string>(StringComparer.Ordinal);
    public ImmutableSortedSet<string> Crowns { get; private set; }
    public LevelArrival Respawn { get; }
    public ArenaPlayer Player { get; private set; }
    public LevelExit? Exit { get; private set; }

    public LevelRoam(LevelStage stage, int savepoint, int rings = NO_RINGS, ImmutableSortedSet<string>? crowns = null, LyricHero hero = LyricHero.Sonic)
    {
        if (rings is < NO_RINGS or > MAX_RINGS)
            throw new ArgumentOutOfRangeException(nameof(rings), "The ring bank holds 0 to 999,999 rings.");

        Stage = stage;
        Rings = rings;
        Crowns = crowns ?? ImmutableSortedSet.Create<string>(StringComparer.Ordinal);
        Respawn = stage.Arrival(savepoint);
        Player = new ArenaPlayer(Respawn.Spawn, Respawn.Heading, FallSpeed: ArenaPlayer.REST, Grounded: false, AirJumpUsed: false, Slamming: false,
            Hero: hero, TripleJumpUsed: false, Gliding: false, Climbing: null);
    }

    public LevelExit? Step(ArenaInput input)
    {
        if (Exit != null)
            return Exit;

        var moved = Player.Move(input, Stage.Terrain);
        var fell = !moved.Grounded && moved.Feet.Z < Respawn.Spawn.Z - PIT_DEPTH && !Stage.Terrain.Height(moved.Feet, float.MinValue, moved.Feet.Z).HasValue;
        Player = fell ? new ArenaPlayer(Respawn.Spawn, Respawn.Heading, FallSpeed: ArenaPlayer.REST, Grounded: false, AirJumpUsed: false, Slamming: false,
            Hero: moved.Hero, TripleJumpUsed: false, Gliding: false, Climbing: null) : moved;
        var collected = fell ? Collected : Stage.Rings.Collect(moved.Feet, Collected);
        Rings = Math.Min(MAX_RINGS, Rings + collected.Count - Collected.Count);
        Collected = collected;
        Crowns = fell ? Crowns : Crowns.Union(Stage.Crowns.Where(crown => crown.Touches(LevelCrown.Pelvis(moved.Feet, moved.Hero))).Select(crown => crown.Stat));
        Exit = !fell && Stage.Exits.Where(exit => exit.Reached(moved.Feet)).ToArray() is [var reached, ..] ? reached : null;
        return Exit;
    }
}
