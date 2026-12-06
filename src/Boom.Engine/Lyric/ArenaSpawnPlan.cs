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
        if (enemies.IsDefaultOrEmpty || enemies.Any(spawn => string.IsNullOrWhiteSpace(spawn.Kind)
            || !float.IsFinite(spawn.Position.X) || !float.IsFinite(spawn.Position.Y) || !float.IsFinite(spawn.Position.Z)
            || !float.IsFinite(spawn.Heading) || spawn.Id.Index < NONE || spawn.Wave < NONE || spawn.ActivationTick < NONE || spawn.DelayTicks < NONE)
            || enemies.Select(spawn => spawn.Id).Distinct().Count() != enemies.Length)
            throw new InvalidDataException("Invalid or duplicate opening arena spawns.");

        Enemies = enemies;
    }

    public IEnumerable<ArenaSpawn> Activate(int elapsedTicks) => Enemies.Where(spawn => spawn.ActivationTick == elapsedTicks);

    public static ArenaSpawnPlan Read(Stream input) => JsonSerializer.Deserialize(input, LyricJsonContext.CONFIGURED.ArenaSpawnPlan)
        ?? throw new InvalidDataException("Missing opening arena spawn plan.");

    public void Write(Stream output) => JsonSerializer.Serialize(output, this, LyricJsonContext.CONFIGURED.ArenaSpawnPlan);
}
