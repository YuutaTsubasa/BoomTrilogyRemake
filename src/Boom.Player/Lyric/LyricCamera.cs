using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display.Scene;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Player.Lyric;

internal static class LyricCamera
{
    private const float FIELD_OF_VIEW = MathF.PI / 3f, NEAR = .25f, FAR = 1200f, HALF = .5f, LEVEL = 0f, OPAQUE = 1f;
    private const float CHASE_BACK = 7.5f, CHASE_UP = 3.2f, LOOK_UP = 1.4f, ARENA_BACK = 9f, ARENA_UP = 4.2f;
    private const float FOG_START = 250f, FOG_END = FAR;

    public static SceneLight Light(LyricSceneLight original) =>
        new((original.Sky + original.Ground) * HALF, original.SunDirection, original.Sun, original.Sky, FOG_START, FOG_END);

    public static SceneView Look((Vector3 Eye, Vector3 Target, float FieldOfView) shot, float aspect, SceneLight light)
    {
        var view = Matrix4x4.CreateLookAt(shot.Eye, shot.Target, Vector3.UnitZ);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(shot.FieldOfView, aspect, NEAR, FAR);
        return new(view, projection, shot.Eye, light, new(light.FogColor, OPAQUE));
    }

    public static (Vector3 Eye, Vector3 Target, float FieldOfView) Follow(ChaseCameraView view) => (view.Eye, view.Eye + view.Forward, view.FieldOfView);

    public static (Vector3 Eye, Vector3 Target, float FieldOfView) Chase(Vector3 feet, Vector3 forward)
    {
        var flat = Vector3.Normalize(forward with { Z = LEVEL });
        return (feet + flat * CHASE_BACK + Vector3.UnitZ * CHASE_UP, feet + Vector3.UnitZ * LOOK_UP, FIELD_OF_VIEW);
    }

    public static (Vector3 Eye, Vector3 Target, float FieldOfView) Arena(Vector3 feet, float heading)
    {
        var forward = new Vector3(MathF.Sin(heading), MathF.Cos(heading), LEVEL);
        return (feet - forward * ARENA_BACK + Vector3.UnitZ * ARENA_UP, feet + Vector3.UnitZ * LOOK_UP, FIELD_OF_VIEW);
    }
}
