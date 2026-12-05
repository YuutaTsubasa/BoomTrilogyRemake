using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct CheckpointVolume(Vector3 Center, float Radius, ChaseTrigger? Box = null)
{
    public bool Contains(Vector3 feet) => Box?.Contains(feet) ?? Vector3.DistanceSquared(feet, Center) <= Radius * Radius;
}

public readonly record struct LevelCheckpoint(string Name, int Number, Vector3 Spawn, float Heading, ImmutableArray<CheckpointVolume> Volumes)
{
    public bool Reached(Vector3 feet) => !Volumes.IsDefault && Volumes.Any(volume => volume.Contains(feet));
}
