using System.Text.Json.Serialization;
using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct ArenaEnemyId(int Controller, int Point, int Index);
[method: JsonConstructor]
public readonly record struct ArenaSpawn(ArenaEnemyId Id, string Kind, Vector3 Position, float Heading, int Wave, int ActivationTick, int DelayTicks);

public sealed class ArenaSpawnPlan
{
    private const int NONE = 0;
    public ImmutableArray<ArenaSpawn> Enemies { get; }

    public ArenaSpawnPlan(ImmutableArray<ArenaSpawn> enemies)
    {
        if (enemies.IsDefaultOrEmpty || !enemies.All(_Placed) || !enemies.All(_Counted)
            || enemies.Select(spawn => spawn.Id).Distinct().Count() != enemies.Length)
            throw new InvalidDataException("Invalid or duplicate opening arena spawns.");

        Enemies = enemies;
    }

    private static bool _Placed(ArenaSpawn spawn) => !string.IsNullOrWhiteSpace(spawn.Kind) && Finite.Point(spawn.Position) && float.IsFinite(spawn.Heading);

    private static bool _Counted(ArenaSpawn spawn) => spawn.Id.Index >= NONE && spawn.Wave >= NONE && spawn.ActivationTick >= NONE && spawn.DelayTicks >= NONE;

    public IEnumerable<ArenaSpawn> Activate(int elapsedTicks) => Enemies.Where(spawn => spawn.ActivationTick == elapsedTicks);

    public static ArenaSpawnPlan Read(Stream input) => JsonSerializer.Deserialize<ArenaSpawnPlan>(input, RoadDefinition.JSON)
        ?? throw new InvalidDataException("Missing opening arena spawn plan.");

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, RoadDefinition.JSON);
}
