using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display.Scene;
using Boom.Remake.Engine.Lyric;

namespace Boom.Remake.Player.Lyric;

public sealed class LyricVisuals
{
    public const string SCENE_ID = "rol.scene.lyrics-tomb", SCENE_PREFIX = "rol.scene.";
    public const int SWORDSMEN = 8;
    private const string LEVEL = "level01_lyricstomb", SWORDSMAN = "BrbCommando|Swordsman", RING = "objects/gameplay_assets/ring.cgf";
    private const int FIRST = 0, ONE = 1;
    private const LyricHero COMPANION = LyricHero.Tails;
    private const float RING_SPIN = MathF.PI;
    public SceneGeometry Geometry { get; } = new();
    public SceneInstance[] Scenery { get; }
    public SceneLight Light { get; }
    public IReadOnlyDictionary<LyricHero, LyricActor> Heroes { get; }
    public LyricActor? Swordsman { get; }
    public int? Ring { get; }
    private readonly string?[] _entities;

    public LyricVisuals(Func<string, byte[]> read, string level = LEVEL, bool swordsmen = true)
    {
        var scene = LyricSceneGeometry.ReadScene(level, read(SceneId(level)));
        Light = LyricCamera.Light(scene.Light ?? throw new InvalidDataException("The level scene has no original lighting."));
        var models = scene.Meshes.ToDictionary(pair => pair.Key, pair => Geometry.Add(pair.Value), StringComparer.OrdinalIgnoreCase);
        var placed = (scene.Brushes ?? []).Where(brush => models.ContainsKey(brush.Path)).ToArray();
        Scenery = placed.Select(brush => new SceneInstance(models[brush.Path], brush.Transform)).ToArray();
        _entities = placed.Select(brush => brush.Entity).ToArray();
        var cast = new LyricOpeningCast(read);
        Heroes = Enum.GetValues<LyricHero>().ToDictionary(hero => hero, hero => new LyricActor(cast.Find(hero.ToString()), Geometry, ONE));
        Swordsman = swordsmen ? new LyricActor(cast.Find(SWORDSMAN), Geometry, SWORDSMEN) : null;
        Ring = models.TryGetValue(RING, out var ring) ? ring : null;
    }

    public SceneInstance[] Frame(SceneRenderer renderer, LyricSession session)
    {
        var actor = Heroes[session.Hero];
        var hero = actor.Models[FIRST];
        renderer.Pose(hero, actor.Vertices(session.Clip, session.ClipSeconds));
        var swordsman = Swordsman ?? throw new InvalidOperationException("The opening draws swordsmen; load them with the visuals.");
        var drawn = session.Swordsmen.Take(swordsman.Models.Length).ToArray();
        var poses = drawn.Select(enemy => enemy.Clip).Distinct().ToDictionary(clip => clip, clip => swordsman.Vertices(clip, session.Seconds));
        var enemies = drawn.Select((enemy, slot) =>
        {
            var model = swordsman.Models[slot];
            renderer.Pose(model, poses[enemy.Clip]);
            return new SceneInstance(model, Placement(enemy.Position, enemy.Heading));
        });
        var spin = Matrix4x4.CreateRotationZ(session.Seconds * RING_SPIN);
        var rings = Ring is int shape ? session.Rings.Select(position => new SceneInstance(shape, spin * Matrix4x4.CreateTranslation(position))) : [];
        return Moved(session.Moved).Append(new SceneInstance(hero, Placement(session.Run.Feet, session.Heading))).Concat(_Companion(renderer, session))
            .Concat(enemies).Concat(rings).ToArray();
    }

    private IEnumerable<SceneInstance> _Companion(SceneRenderer renderer, LyricSession session)
    {
        if (session.Companion is not {} place)
            return [];

        var actor = Heroes[COMPANION];
        var model = actor.Models[FIRST];
        renderer.Pose(model, actor.Vertices(session.Clip, session.ClipSeconds));
        return [new SceneInstance(model, Placement(place.Feet, place.Heading))];
    }

    public SceneInstance[] Frame(SceneRenderer renderer, LevelSession session)
    {
        var actor = Heroes[session.Player.Hero];
        var hero = actor.Models[FIRST];
        renderer.Pose(hero, actor.Vertices(session.Clip, session.ClipSeconds));
        var spin = Matrix4x4.CreateRotationZ(session.Seconds * RING_SPIN);
        var rings = Ring is int shape ? session.Rings.Select(position => new SceneInstance(shape, spin * Matrix4x4.CreateTranslation(position))) : [];
        return Scenery.Append(new SceneInstance(hero, Placement(session.Player.Feet, session.Player.Heading))).Concat(rings).ToArray();
    }

    public IEnumerable<SceneInstance> Moved(IReadOnlyDictionary<string, Vector3> offsets) => offsets.Count == FIRST ? Scenery
        : Scenery.Select((instance, index) => _entities[index] is string entity && offsets.TryGetValue(entity, out var offset)
            ? instance with { World = instance.World * Matrix4x4.CreateTranslation(offset) }
            : instance);

    public static IEnumerable<string> Needs(string level, bool swordsmen) =>
        [SceneId(level), .. Enum.GetValues<LyricHero>().Select(hero => LyricOpeningCast.Id(hero.ToString())), .. swordsmen ? [LyricOpeningCast.Id(SWORDSMAN)] : Array.Empty<string>()];

    public static string SceneId(string level) => string.Equals(level, LEVEL, StringComparison.OrdinalIgnoreCase)
        ? SCENE_ID
        : SCENE_PREFIX + LevelStage.AssetId(level)[LevelStage.ASSET_PREFIX.Length..];

    public static Matrix4x4 Placement(Vector3 feet, float heading) => Matrix4x4.CreateRotationZ(-heading) * Matrix4x4.CreateTranslation(feet);
}
