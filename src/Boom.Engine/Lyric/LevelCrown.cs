using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct LevelCrown(string Stat, Vector3 Position)
{
    public const float MAGNETIC_CROWN_RADIUS = .6f, HERO_PELVIS_TARGET_RADIUS = .9f, REACH = MAGNETIC_CROWN_RADIUS + HERO_PELVIS_TARGET_RADIUS;
    public const float SONIC_BIND_POSE_PELVIS_HEIGHT = .487f;

    public bool Touches(Vector3 pelvis) => Vector3.DistanceSquared(pelvis, Position) < REACH * REACH;
}
