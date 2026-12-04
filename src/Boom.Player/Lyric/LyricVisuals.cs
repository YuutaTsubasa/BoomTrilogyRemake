using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display.Scene;

namespace Boom.Remake.Player.Lyric;

public sealed class LyricVisuals
{
    public const string SCENE_ID = "rol.scene.lyrics-tomb";
    private const string LEVEL = "level01_lyricstomb", SONIC = "Sonic", SONIC_ID = "rol.model.sonic";
    private const int FIRST = 0, ONE_STREAM = 1;
    public SceneGeometry Geometry { get; } = new();
    public SceneInstance[] Scenery { get; }
    public SceneLight Light { get; }
    public int Sonic { get; }
    public LyricSkinnedPose SonicPose { get; }
    private readonly Vector2[] _sonicUv;

    public LyricVisuals(Func<string, byte[]> read)
    {
        var scene = LyricSceneGeometry.ReadScene(LEVEL, read(SCENE_ID));
        Light = LyricCamera.Light(scene.Light ?? throw new InvalidDataException("The level scene has no original lighting."));
        var models = scene.Meshes.ToDictionary(pair => pair.Key, pair => Geometry.Add(pair.Value), StringComparer.OrdinalIgnoreCase);
        Scenery = (scene.Brushes ?? []).Where(brush => models.ContainsKey(brush.Path))
            .Select(brush => new SceneInstance(models[brush.Path], brush.Transform)).ToArray();
        var sonic = LyricHeroAsset.Read(SONIC, read(SONIC_ID)) ?? throw new InvalidDataException("Missing the Wii U rig for Sonic.");
        SonicPose = new LyricSkinnedPose(sonic);
        var skinned = sonic.Parts.Where(part => part.Vertices.Length == sonic.Vertices.Length).ToArray();
        if (skinned.Select(part => (part.Vertices, part.Normals, part.Uv)).Distinct().Count() != ONE_STREAM)
            throw new InvalidDataException("Sonic's skinned parts must share one vertex stream.");

        _sonicUv = skinned[FIRST].Uv;
        Sonic = Geometry.Add(skinned);
    }

    public SceneVertex[] SonicVertices(string clip, float seconds)
    {
        var mesh = SonicPose.Pose(clip, seconds);
        return mesh.Positions.Select((position, i) => new SceneVertex(position, mesh.Normals[i], _sonicUv[i])).ToArray();
    }

    public static Matrix4x4 Placement(Vector3 feet, float heading) => Matrix4x4.CreateRotationZ(-heading) * Matrix4x4.CreateTranslation(feet);
}
