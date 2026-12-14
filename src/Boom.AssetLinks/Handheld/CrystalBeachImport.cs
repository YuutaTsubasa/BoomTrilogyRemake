using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Boom.Remake.Engine;

namespace Boom.Remake.Assets.Handheld;

internal readonly record struct CrystalBeachStage(int Version, Vector2 Spawn, float CollisionDepth, PlanarTriggerBounds View,
    float CameraHeight, string SceneAsset, PlanarBody Body, PlanarMotionTuning Tuning, AdventureClearGoal Goal,
    ImmutableArray<PlanarCollisionLayer> CollisionLayers, PlanarTerrainEdge[] Terrain, PlanarTriggerBounds[] Pickups,
    PlanarPassage[] Passages, PlanarDamageRules Damage, float[] PickupDepths, string[] PickupNodes, PlanarCheckpoint[] Checkpoints, PlanarFloorSpring[] FloorSprings);

[JsonSourceGenerationOptions(IncludeFields = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(CrystalBeachStage))]
internal sealed partial class CrystalBeachJson : JsonSerializerContext;

internal static class CrystalBeachImport
{
    private const string STAGE = "Coast/Beach01", RECORD = "Beach01", SCENE = "sc.scene.beach", SCRIPTS = "/Scripts/";
    private const string TUNING = "Tuning.xmb", RECORDS = "LevelRecords.xmb", COLLISION = "collision.dat";
    private const string ID = "Id", LEVEL = "Level", NAME = "Name", VALUE = "Value";
    private const string GRAVITY = "Sonic.Physics.Gravity", SPEED = "Sonic.Movement.MaxManualSpeed";
    private const string TERMINAL = "Sonic.Movement.TerminalVelocity", JUMP = "Sonic.Movement.JumpHeight";
    private const string DOUBLE_JUMP = "Sonic.Movement.DoubleJumpHeight", H_COUNT = "Sonic.Movement.MaxAirDashesH", V_COUNT = "Sonic.Movement.MaxAirDashesV";
    private const string LR = "Sonic.AirDash.LR.Impulse", UP = "Sonic.AirDash.Up.Impulse", DOWN = "Sonic.AirDash.Down.Impulse";
    private const string LR_TIME = "Sonic.AirDash.LR.Duration", UP_TIME = "Sonic.AirDash.Up.Duration", RETAINED = "Sonic.AirDash.RetainedSpeed";
    private const int AFTER_SLASH = 1;
    private const char SLASH = '/';
    private const int VERSION = 1, FIRST = 0, WORD = sizeof(float);
    private const uint SECONDS = 3747484206, RINGS = 1504644722;
    private const float RADIUS = .45f, HEIGHT = 1.7f, SNAP = .75f, WALKABLE = .22f, FALL_MARGIN = 18f, CAMERA_HEIGHT = 16f;
    private const float ACCELERATION = 90f, TWICE = 2f;

    internal static Action<Stream> Read(CardAssetReader card, string archive)
    {
        var collision = card.Read(archive[..(archive.LastIndexOf(SLASH) + AFTER_SLASH)] + COLLISION, HandheldCollision.Read);
        var layers = collision.Select(layer => layer.ToPlanar()).ToImmutableArray();
        var prefab = CrystalFloorSpringPrefab.Read(_ReadFile(card, CrystalFloorSpringPrefab.PATH));
        var layout = CrystalBeachLayout.Read(_ReadFile(card, archive), prefab);
        var view = new PlanarTriggerBounds(layers.Select(l => l.Min).Aggregate(Vector2.Min), layers.Select(l => l.Max).Aggregate(Vector2.Max));
        var spawn = layout.Spawn;
        var tuning = _Tuning(_Script(card, TUNING));
        var goal = Goal(_Script(card, RECORDS), layout.Exit);
        var stage = new CrystalBeachStage(VERSION, new(spawn.X, spawn.Y), spawn.Z, view, CAMERA_HEIGHT, SCENE,
            new(RADIUS, HEIGHT, SNAP, WALKABLE, SNAP), tuning, goal, layers, [], Array.ConvertAll(layout.Rings, ring => CrystalBeachLayout.Reach(ring.Local.Translation)),
            layout.Passages, new([], view.Min.Y - FALL_MARGIN, FIRST), Array.ConvertAll(layout.Rings, ring => ring.Local.Translation.Z),
            Array.ConvertAll(layout.Rings, ring => ring.Name), layout.Checkpoints, layout.FloorSprings);
        return output => JsonSerializer.Serialize(output, stage, CrystalBeachJson.Default.CrystalBeachStage);
    }

    internal static AdventureClearGoal Goal(IEnumerable<HandheldScriptNode> levels, Vector3 exit)
    {
        var records = levels.Where(n => n.Attribute(ID)?.Text == RECORD && n.Kind == HandheldNameHash.Compute(LEVEL)).ToArray();
        if (records is not [var record])
            throw new InvalidDataException("Expected one Beach01 score record.");

        return new(STAGE, CrystalBeachLayout.Reach(exit), _Target(record, RINGS),
            (long)_Target(record, SECONDS) * FixedStepClock.STEPS_PER_SECOND, exit.Z);
    }

    private static int _Target(HandheldScriptNode node, uint key)
    {
        if (node.Attributes.Where(a => a.Key == key).ToArray() is not [var field])
            throw new InvalidDataException("Invalid Beach01 score target.");

        var value = key == SECONDS ? (double)field.ReadSingle() : field.ReadInt32();
        if (!double.IsFinite(value) || value <= FIRST || value > int.MaxValue || value != Math.Truncate(value))
            throw new InvalidDataException("Invalid Beach01 score target.");

        return (int)value;
    }

    private static PlanarMotionTuning _Tuning(IEnumerable<HandheldScriptNode> nodes)
    {
        var values = nodes.ToLookup(n => n.Attribute(NAME)?.Text, n => n.Attribute(VALUE), StringComparer.OrdinalIgnoreCase);
        var gravity = -Scalar(GRAVITY, WORD);
        var air = new PlanarAirActions(MathF.Sqrt(TWICE * gravity * Scalar(DOUBLE_JUMP)), Scalar(LR), Scalar(LR_TIME), Field(H_COUNT).ReadInt32(),
            Scalar(UP), Scalar(DOWN), Scalar(UP_TIME), Field(V_COUNT).ReadInt32(), Scalar(RETAINED));
        var tuning = new PlanarMotionTuning(Scalar(SPEED), ACCELERATION, gravity,
            Scalar(TERMINAL), MathF.Sqrt(TWICE * gravity * Scalar(JUMP)), air);
        if (!Positive(tuning.Speed) || !Positive(tuning.Gravity) || !Positive(tuning.TerminalSpeed) || !Positive(tuning.JumpSpeed) || !air.Valid())
            throw new InvalidDataException("Invalid card movement tuning.");

        return tuning;

        float Scalar(string name, int component = FIRST) => Field(name).ReadSingle(component);
        HandheldScriptAttribute Field(string name) => values[name].LastOrDefault(a => a.HasValue)
            ?? throw new InvalidDataException($"Missing card tuning {name}.");
        static bool Positive(float number) => float.IsFinite(number) && number > FIRST;
    }

    private static IEnumerable<HandheldScriptNode> _Script(CardAssetReader card, string name) =>
        HandheldScriptReader.Read(_ReadFile(card, SCRIPTS + name)).SelectMany(root => root.Children);

    private static byte[] _ReadFile(CardAssetReader card, string path) => card.Read(path, (source, length) =>
    {
        if (length > Array.MaxLength)
            throw new InvalidDataException($"The card entry {path} exceeds the maximum array length.");

        var bytes = new byte[(int)length];
        source.ReadExactly(bytes);
        return bytes;
    });
}
