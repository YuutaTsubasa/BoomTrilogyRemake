using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display.Scene;

namespace Boom.Remake.Player.Lyric;

internal sealed class LyricVisuals
{
    public const string LEVEL = "level01_lyricstomb", SCENE_ID = "rol.scene.lyrics-tomb";
    private const string SONIC = "Sonic", SONIC_ID = "rol.model.sonic", SWORDSMAN = "commando_swordsman", SWORDSMAN_ID = "rol.model.commando-swordsman";
    private const int SWORDSMEN = 8, FIRST = 0;
    public SceneGeometry Geometry { get; } = new();
    public SceneInstance[] Scenery { get; }
    public SceneLight Light { get; }
    public int Sonic { get; }
    public SkinnedPose SonicPose { get; }
    public int[] Swordsmen { get; }
    public SkinnedPose SwordsmanPose { get; }

    public LyricVisuals(Func<string, byte[]> read)
    {
        var scene = LyricSceneGeometry.ReadScene(LEVEL, read(SCENE_ID));
        Light = LyricCamera.Light(scene.Light ?? throw new InvalidDataException("The level scene has no original lighting."));
        var models = scene.Meshes.ToDictionary(pair => pair.Key, pair => Geometry.Add(pair.Value), StringComparer.OrdinalIgnoreCase);
        Scenery = (scene.Brushes ?? []).Where(brush => models.ContainsKey(brush.Path))
            .Select(brush => new SceneInstance(models[brush.Path], brush.Transform)).ToArray();
        var sonic = _Rig(SONIC, read(SONIC_ID));
        SonicPose = new SkinnedPose(sonic);
        Sonic = Geometry.Add(sonic.Parts);
        var swordsman = _Rig(SWORDSMAN, read(SWORDSMAN_ID));
        SwordsmanPose = new SkinnedPose(swordsman);
        Swordsmen = Enumerable.Range(FIRST, SWORDSMEN).Select(_ => Geometry.Add(swordsman.Parts)).ToArray();
    }

    private static LyricHeroAsset _Rig(string name, byte[] glb) =>
        LyricHeroAsset.Read(name, glb) ?? throw new InvalidDataException($"Missing the Wii U rig for {name}.");

    public static Matrix4x4 Placement(Vector3 feet, float heading) => Matrix4x4.CreateRotationZ(-heading) * Matrix4x4.CreateTranslation(feet);
}
