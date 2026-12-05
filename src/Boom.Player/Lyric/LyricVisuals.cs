using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display.Scene;

namespace Boom.Remake.Player.Lyric;

public sealed class LyricVisuals
{
    public const string SCENE_ID = "rol.scene.lyrics-tomb";
    public const int SWORDSMEN = 8;
    private const string LEVEL = "level01_lyricstomb", SONIC = "Sonic", SWORDSMAN = "BrbCommando|Swordsman", RING = "objects/gameplay_assets/ring.cgf";
    private const int FIRST = 0, ONE = 1;
    private const float RING_SPIN = MathF.PI;
    public SceneGeometry Geometry { get; } = new();
    public SceneInstance[] Scenery { get; }
    public SceneLight Light { get; }
    public LyricActor Sonic { get; }
    public LyricActor Swordsman { get; }
    public int? Ring { get; }

    public LyricVisuals(Func<string, byte[]> read)
    {
        var scene = LyricSceneGeometry.ReadScene(LEVEL, read(SCENE_ID));
        Light = LyricCamera.Light(scene.Light ?? throw new InvalidDataException("The level scene has no original lighting."));
        var models = scene.Meshes.ToDictionary(pair => pair.Key, pair => Geometry.Add(pair.Value), StringComparer.OrdinalIgnoreCase);
        Scenery = (scene.Brushes ?? []).Where(brush => models.ContainsKey(brush.Path))
            .Select(brush => new SceneInstance(models[brush.Path], brush.Transform)).ToArray();
        var cast = new LyricOpeningCast(read);
        Sonic = new LyricActor(cast.Find(SONIC), Geometry, ONE);
        Swordsman = new LyricActor(cast.Find(SWORDSMAN), Geometry, SWORDSMEN);
        Ring = models.TryGetValue(RING, out var ring) ? ring : null;
    }

    public SceneInstance[] Frame(SceneRenderer renderer, LyricSession session)
    {
        var hero = Sonic.Models[FIRST];
        renderer.Pose(hero, Sonic.Vertices(session.Clip, session.Seconds));
        var drawn = session.Swordsmen.Take(Swordsman.Models.Length).ToArray();
        var poses = drawn.Select(enemy => enemy.Clip).Distinct().ToDictionary(clip => clip, clip => Swordsman.Vertices(clip, session.Seconds));
        var enemies = drawn.Select((enemy, slot) =>
        {
            var model = Swordsman.Models[slot];
            renderer.Pose(model, poses[enemy.Clip]);
            return new SceneInstance(model, Placement(enemy.Position, enemy.Heading));
        });
        var spin = Matrix4x4.CreateRotationZ(session.Seconds * RING_SPIN);
        var rings = Ring is int shape ? session.Rings.Select(position => new SceneInstance(shape, spin * Matrix4x4.CreateTranslation(position))) : [];
        return Scenery.Append(new SceneInstance(hero, Placement(session.Run.Feet, session.Heading))).Concat(enemies).Concat(rings).ToArray();
    }

    public static Matrix4x4 Placement(Vector3 feet, float heading) => Matrix4x4.CreateRotationZ(-heading) * Matrix4x4.CreateTranslation(feet);
}
