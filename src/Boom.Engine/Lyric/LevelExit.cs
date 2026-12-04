using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct LevelExit(string Trigger, ImmutableArray<ChaseTrigger> Areas, string? Movie, string Level, int Savepoint)
{
    public bool Reached(Vector3 feet) => !Areas.IsDefault && Areas.Any(area => area.Contains(feet));
}

public readonly record struct LevelArrival(string Name, int Savepoint, Vector3 Spawn, float Heading);
