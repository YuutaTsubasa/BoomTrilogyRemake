using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct LevelCrown(string Stat, Vector3 Position)
{
    public const float MAGNETIC_CROWN_RADIUS = .6f, HERO_PELVIS_TARGET_RADIUS = .9f, REACH = MAGNETIC_CROWN_RADIUS + HERO_PELVIS_TARGET_RADIUS;
    public const float SONIC_BIND_POSE_PELVIS_HEIGHT = .487f, TAILS_BIND_POSE_PELVIS_HEIGHT = .345f;
    public const float KNUCKLES_BIND_POSE_PELVIS_HEIGHT = .613f, AMY_BIND_POSE_PELVIS_HEIGHT = .423f;

    public bool Touches(Vector3 pelvis) => Vector3.DistanceSquared(pelvis, Position) < REACH * REACH;

    public static Vector3 Pelvis(Vector3 feet, LyricHero hero) => feet + Vector3.UnitZ * hero switch
    {
        LyricHero.Tails => TAILS_BIND_POSE_PELVIS_HEIGHT,
        LyricHero.Knuckles => KNUCKLES_BIND_POSE_PELVIS_HEIGHT,
        LyricHero.Amy => AMY_BIND_POSE_PELVIS_HEIGHT,
        _ => SONIC_BIND_POSE_PELVIS_HEIGHT,
    };
}
