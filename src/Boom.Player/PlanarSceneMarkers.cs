using System.Collections.Immutable;
using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display.Scene;
using Boom.Remake.Engine;
using SDL;

namespace Boom.Remake.Player;

internal sealed class PlanarSceneMarkers(SceneGeometry geometry, PlanarStageDefinition stage, IReadOnlySet<int> modeledRings, IReadOnlySet<string> sceneNodes)
{
    private const int FIRST = 0, SECOND = 1, THIRD = 2, FOURTH = 3;
    private const float NONE = 0f, ONE = 1f, MINIMUM = .025f, HALF = .5f, MARKER_DEPTH = .125f, ACTOR_DEPTH = .25f;
    private const string MARKER = "preview marker";
    private static readonly Vector3[] POSITIONS = [Vector3.Zero, Vector3.UnitX, Vector3.UnitX + Vector3.UnitY, Vector3.UnitY];
    private static readonly CryPart QUAD = new(MARKER, FIRST, POSITIONS, Array.ConvertAll(POSITIONS, _ => Vector3.UnitZ),
        Array.ConvertAll(POSITIONS, _ => Vector2.Zero), [FIRST, SECOND, THIRD, FIRST, THIRD, FOURTH]);

    private readonly int _actor = _Model(geometry, PlanarStageView.PLAYER);
    private readonly int _protected = _Model(geometry, PlanarStageView.PROTECTED);
    private readonly int _shield = _Model(geometry, PlanarStageView.SHIELD);
    private readonly int _ring = _Model(geometry, PlanarStageView.PICKUP);
    private readonly ImmutableArray<PlanarTriggerBounds> _treasureBounds = stage.Treasures.IsDefaultOrEmpty ? [] : [.. stage.Treasures.Select(treasure => treasure.Bounds)];
    private readonly int _treasure = _Model(geometry, PlanarStageView.TREASURE);
    private readonly int _exit = _Model(geometry, PlanarStageView.EXIT);
    private readonly int _hazard = _Model(geometry, PlanarStageView.HAZARD);
    private readonly int _checkpoint = _Model(geometry, PlanarStageView.CHECKPOINT);
    private readonly PlanarCheckpoint[] _checkpointMarkers = stage.Checkpoints.IsDefault ? [] : [.. stage.Checkpoints.Where(c => c.Post is not {} p || !sceneNodes.Contains(p.Name))];
    private readonly int _passage = _Model(geometry, PlanarStageView.PASSAGE);
    private readonly int _lockedPassage = _Model(geometry, PlanarStageView.LOCKED_PASSAGE);
    private readonly PlanarPassageEntrance[] _entrances = stage.PassageEntrances();
    private readonly int _launch = _Model(geometry, PlanarStageView.LAUNCH);
    private readonly int _target = _Model(geometry, PlanarStageView.TARGET);

    public IEnumerable<SceneInstance> Frame(CrystalAdventureRun run, float front, float eye)
    {
        var gap = eye - front;
        var z = front + gap * MARKER_DEPTH;
        var actorZ = front + gap * ACTOR_DEPTH;
        var feet = run.Motion.Feet;
        var bounds = new PlanarTriggerBounds(feet - new Vector2(stage.Body.Radius, NONE), feet + new Vector2(stage.Body.Radius, stage.Body.Height));
        var markers = _Uncollected(_ring, stage.Pickups, index => modeledRings.Contains(index) || !run.PickupVisible(index), z)
            .Concat(_Instances(_ring, run.LooseRings, z))
            .Concat(_Uncollected(_treasure, _treasureBounds, run.CollectedTreasure, z))
            .Concat(_Uncollected(_shield, stage.Shields, run.CollectedShield, z))
            .Concat(_Instances(_hazard, stage.Damage?.Hazards ?? [], z))
            .Concat(_Instances(_target, stage.Homing?.Targets ?? [], z))
            .Concat(_Passages(run.ActorName, run.Motion.Depth, z))
            .Concat(_Instances(_launch, stage.LaunchPads.IsDefault ? [] : stage.LaunchPads.Select(pad => pad.Trigger), z))
            .Concat(_Instances(_checkpoint, _checkpointMarkers.Where(point => point.OnPlane(run.Motion.Depth)).Select(point => point.Trigger), z));
        return markers.Append(_Instance(_exit, stage.Goal.Exit, z)).Append(_Instance(_ActorModel(run), bounds, actorZ));
    }

    private IEnumerable<SceneInstance> _Passages(string? actor, float? collisionDepth, float depth) =>
        _entrances.Select(entrance => _Instance(entrance.Allows(actor, collisionDepth) ? _passage : _lockedPassage, entrance.Bounds, depth));

    private int _ActorModel(CrystalAdventureRun run) => run switch
    {
        { Shielded: true } => _shield,
        { Protected: true } => _protected,
        _ => _actor,
    };

    private static int _Model(SceneGeometry geometry, SDL_Color color)
    {
        var tint = new Vector4(color.r, color.g, color.b, color.a) / byte.MaxValue;
        return geometry.Add([QUAD], _ => new(NONE, Lit: false, SceneComposite.Opaque, tint, new(Vector2.One, NONE, NONE)));
    }

    private static IEnumerable<SceneInstance> _Uncollected(int model, ImmutableArray<PlanarTriggerBounds> bounds,
        Func<int, bool> collected, float depth) => bounds.IsDefaultOrEmpty ? [] : Enumerable.Range(FIRST, bounds.Length)
        .Where(index => !collected(index)).Select(index => _Instance(model, bounds[index], depth));

    private static IEnumerable<SceneInstance> _Instances(int model, IEnumerable<PlanarTriggerBounds> bounds, float depth) =>
        bounds.Select(bound => _Instance(model, bound, depth));

    private static SceneInstance _Instance(int model, PlanarTriggerBounds bounds, float depth)
    {
        var span = bounds.Max - bounds.Min;
        var size = Vector2.Max(span, new Vector2(MINIMUM));
        var min = bounds.Min - (size - span) * HALF;
        return new(model, Matrix4x4.CreateScale(new Vector3(size, ONE)) * Matrix4x4.CreateTranslation(new Vector3(min, depth)));
    }
}
