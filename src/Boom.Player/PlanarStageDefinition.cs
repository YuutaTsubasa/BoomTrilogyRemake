using System.Collections.Immutable;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Boom.Remake.Engine;

namespace Boom.Remake.Player;

internal readonly record struct PlanarPassageEntrance(PlanarTriggerBounds Bounds, ImmutableArray<PlanarPassage> Links)
{
    public bool Allows(string? actor, float? depth = null) => Links.Any(link => link.Allows(actor, depth));
}

[method: JsonConstructor]
internal readonly record struct PlanarStageDefinition(int Version, Vector2 Spawn, PlanarTriggerBounds View, PlanarBody Body,
    PlanarMotionTuning Tuning, AdventureClearGoal Goal, ImmutableArray<PlanarTerrainEdge> Terrain, ImmutableArray<PlanarTriggerBounds> Pickups,
    PlanarDamageRules? Damage = null, ImmutableArray<PlanarCheckpoint> Checkpoints = default, PlanarHomingRules? Homing = null,
    ImmutableArray<PlanarActor> Actors = default, ImmutableArray<PlanarPassage> Passages = default,
    ImmutableArray<PlanarTriggerBounds> Shields = default, float? CameraHeight = null, string? SceneAsset = null, ImmutableArray<PlanarTreasure> Treasures = default,
    ImmutableArray<PlanarLaunchPad> LaunchPads = default, ImmutableArray<PlanarCollisionLayer> CollisionLayers = default,
    float? CollisionDepth = null, ImmutableArray<float> PickupDepths = default, ImmutableArray<string> PickupNodes = default,
    ImmutableArray<PlanarFloorSpring> FloorSprings = default)
{
    private const int SCHEMA = 1, NO_TREASURES = 0;
    private const long MINIMUM_TICKS = 0, STREAM_START = 0;
    private const float MINIMUM = 0f, UNIT = 1f, FULL_TURN = 360f;
    [JsonIgnore] public string? CheckpointLayout { get; private init; }

    internal int TreasureCount => Treasures.IsDefault ? NO_TREASURES : Treasures.Length;

    internal PlanarPassageEntrance[] PassageEntrances() => Passages.IsDefaultOrEmpty ? [] : Passages
        .GroupBy(link => link.Entrance).Select(group => new PlanarPassageEntrance(group.Key, [.. group])).ToArray();

    public static PlanarStageDefinition Read(Stream source)
    {
        using var content = new MemoryStream();
        source.CopyTo(content);
        content.Position = STREAM_START;
        var stage = JsonSerializer.Deserialize(content, PlanarStageJson.Default.PlanarStageDefinition);
        if (stage.Version != SCHEMA || string.IsNullOrWhiteSpace(stage.Goal.StageId) || !stage._ValidGeometry() || !stage._ValidMotion())
            throw new InvalidDataException("Invalid planar stage definition.");

        if (stage.Damage is {} rules && !_ValidDamage(rules, stage.Spawn.Y))
            throw new InvalidDataException("Invalid planar damage rules.");

        if (!stage.Checkpoints.IsDefault && !stage.Checkpoints.All(stage._ValidCheckpoint))
            throw new InvalidDataException("Invalid planar checkpoints.");

        if (stage.Homing is {} homing && !_ValidHoming(homing))
            throw new InvalidDataException("Invalid planar homing rules.");

        if (!stage.Actors.IsDefaultOrEmpty && !_ValidActors(stage.Actors))
            throw new InvalidDataException("Invalid planar actor profiles.");

        if (!stage.Passages.IsDefault && !stage.Passages.All(stage._ValidPassage))
            throw new InvalidDataException("Invalid planar passages.");

        stage._ValidateCollectibles();
        stage._ValidateLaunchPads();

        var bytes = content.GetBuffer().AsSpan()[..checked((int)content.Length)];
        return stage.Checkpoints.IsDefaultOrEmpty ? stage : stage with { CheckpointLayout = Convert.ToHexString(SHA256.HashData(bytes)) };
    }

    public CrystalAdventureRun Start(SaveSlotFiles slot)
    {
        var terrain = new PlanarTerrain(Terrain, CollisionLayers, CollisionDepth.GetValueOrDefault());
        var grounded = terrain.Move(Spawn, Spawn, Body with { AirborneFloorTolerance = MINIMUM }, grounded: false).Grounded;
        return new CrystalAdventureRun(new(Spawn, Vector2.Zero, grounded), Tuning, terrain, Body, slot, Goal, Pickups,
            Damage, Checkpoints, CheckpointLayout, Homing, Actors, Passages, Shields, Treasures, LaunchPads, PickupDepths, FloorSprings)
            .RestoreCheckpoint();
    }

    private bool _ValidGeometry()
    {
        if (Terrain.IsDefault || Pickups.IsDefault || !_Finite(Spawn) || !_Bounds(Goal.Exit) || (Goal.TeleporterDepth is {} z && !float.IsFinite(z)))
            return false;

        var size = View.Max - View.Min;
        if (!_Bounds(View) || !_Finite(size) || size.X <= MINIMUM || size.Y <= MINIMUM)
            return false;

        return Terrain.All(_ValidEdge) && Pickups.All(_Bounds) && _ValidCamera() && _ValidCollisionLayers()
            && (SceneAsset is null || !string.IsNullOrWhiteSpace(SceneAsset));
    }

    private bool _ValidCollisionLayers() => CollisionLayers.IsDefaultOrEmpty ? CollisionDepth is null
        : CollisionDepth is {} depth && float.IsFinite(depth) && CollisionLayers.All(_ValidCollisionLayer);

    private static bool _ValidCollisionLayer(PlanarCollisionLayer layer) =>
        _Bounds(new(layer.Min, layer.Max)) && float.IsFinite(layer.MinDepth) && float.IsFinite(layer.MaxDepth)
        && layer.MinDepth <= layer.MaxDepth && _ValidLayerEdges(layer.Edges);

    private static bool _ValidLayerEdges(ImmutableArray<PlanarTerrainEdge> edges) =>
        !edges.IsDefaultOrEmpty && edges.All(_ValidEdge);

    private static bool _ValidEdge(PlanarTerrainEdge edge) => _Finite(edge.Start) && _Finite(edge.End) && _Finite(edge.Normal);

    private bool _ValidCamera() => CameraHeight is not {} height
        || (_Positive(height) && PlanarPreviewCamera.Create(View, height).Valid);

    private bool _ValidMotion()
    {
        var bounds = Body;
        return _ValidTuning(Tuning) && _Positive(bounds.Height)
            && _Nonnegative(bounds.Radius, bounds.GroundSnap, bounds.AirborneFloorTolerance, Goal.TargetRings) && Goal.TargetTicks >= MINIMUM_TICKS
            && bounds.WalkableNormal is > MINIMUM and <= UNIT;
    }

    private void _ValidateLaunchPads()
    {
        if (!FloorSprings.IsDefaultOrEmpty && (!CollisionDepth.HasValue || !FloorSprings.All(_ValidFloorSpring)))
            throw new InvalidDataException("Invalid planar floor springs.");

        if (!LaunchPads.IsDefaultOrEmpty && !LaunchPads.All(_ValidLaunchPad))
            throw new InvalidDataException("Invalid planar launch pads.");
    }

    private static bool _ValidFloorSpring(PlanarFloorSpring spring) => _Finite(spring.Center) && float.IsFinite(spring.Depth)
        && _Positive(spring.Radius) && float.IsFinite(spring.Radius * spring.Radius) && _Finite(spring.Velocity) && spring.Velocity.Y > MINIMUM
        && (spring.Path is not {} path || _ValidSpringPath(path, new(spring.Center, spring.Depth)));

    private static bool _ValidSpringPath(PlanarSpringPath path, Vector3 start) => !path.Legs.IsDefaultOrEmpty && _Finite(path.ExitVelocity)
        && path.Legs.All(leg =>
        {
            var end = new Vector3(leg.Destination, leg.Depth);
            var span = Vector3.DistanceSquared(start, end);
            start = end;
            return float.IsFinite(span) && _Positive(leg.Speed / FixedStepClock.STEPS_PER_SECOND);
        });

    private static bool _ValidLaunchPad(PlanarLaunchPad pad) =>
        _Bounds(pad.Trigger) && _Finite(pad.Velocity) && pad.Velocity.Y > MINIMUM;

    private void _ValidateCollectibles()
    {
        if (!PickupNodes.IsDefault && (PickupNodes.Length != Pickups.Length || PickupNodes.Any(string.IsNullOrWhiteSpace)
            || PickupNodes.Distinct(StringComparer.Ordinal).Count() != Pickups.Length))
            throw new InvalidDataException("Expected one unique node name per ring pickup.");

        if (!PickupDepths.IsDefault && (PickupDepths.Length != Pickups.Length || !PickupDepths.All(float.IsFinite)))
            throw new InvalidDataException("Expected one finite depth per ring pickup.");

        if (!Shields.IsDefault && !Shields.All(_Bounds))
            throw new InvalidDataException("Invalid planar shields.");

        if (!_ValidTreasures(Treasures))
            throw new InvalidDataException("Invalid planar treasures.");
    }

    private static bool _ValidTreasures(ImmutableArray<PlanarTreasure> treasures) =>
        treasures.IsDefaultOrEmpty || (treasures.All(treasure => !string.IsNullOrWhiteSpace(treasure.Id) && _Bounds(treasure.Bounds))
        && treasures.Select(treasure => treasure.Id).Distinct(StringComparer.Ordinal).Count() == treasures.Length);

    private static bool _ValidTuning(PlanarMotionTuning movement) =>
        _Positive(movement.Speed, movement.Acceleration, movement.Gravity, movement.TerminalSpeed, movement.JumpSpeed) && (movement.AirActions?.Valid() ?? true);

    private static bool _ValidActors(ImmutableArray<PlanarActor> actors) =>
        actors.All(_ValidActor)
        && actors.Select(actor => actor.Name).Distinct(StringComparer.Ordinal).Count() == actors.Length;

    private static bool _ValidActor(PlanarActor actor) => !string.IsNullOrWhiteSpace(actor.Name) && _ValidTuning(actor.Tuning)
        && (actor.Glide is not {} glide || _ValidGlide(glide, actor.Tuning.TerminalSpeed));

    private static bool _ValidGlide(PlanarGlide glide, float terminalSpeed) =>
        glide.GravityScale is > MINIMUM and <= UNIT && glide.FallSpeed > MINIMUM && glide.FallSpeed <= terminalSpeed;

    private static bool _Positive(params float[] values) => values.All(value => float.IsFinite(value) && value > MINIMUM);
    private static bool _Nonnegative(params float[] values) => values.All(value => float.IsFinite(value) && value >= MINIMUM);
    private static bool _Finite(Vector2 point) => float.IsFinite(point.X) && float.IsFinite(point.Y);
    private static bool _ValidDamage(PlanarDamageRules rules, float spawnY) => !rules.Hazards.IsDefault && rules.Hazards.All(_Bounds)
        && float.IsFinite(rules.FallBelow) && rules.FallBelow <= spawnY && _ValidDamageTiming(rules);
    private static bool _ValidDamageTiming(PlanarDamageRules rules) => rules.GraceTicks >= MINIMUM_TICKS
        && (rules.RingDrops is not {} drops || _ValidRingDrops(drops));
    private static bool _ValidRingDrops(PlanarRingDropRules rules) => rules.Maximum >= MINIMUM && rules.DelayTicks >= MINIMUM_TICKS
        && rules.LifetimeTicks >= rules.DelayTicks && _ValidRingLaunch(rules) && _ValidRingReach(rules);

    private static bool _ValidRingLaunch(PlanarRingDropRules rules) => _Finite(rules.SpeedRange) && _Finite(rules.AngleDegrees)
        && rules.SpeedRange.X >= MINIMUM && rules.SpeedRange.X <= rules.SpeedRange.Y && _ValidRingAngles(rules.AngleDegrees);

    private static bool _ValidRingAngles(Vector2 range) => range.X >= -FULL_TURN && range.X <= range.Y && range.Y <= FULL_TURN;

    private static bool _ValidRingReach(PlanarRingDropRules rules) => _Finite(rules.CollectOffset) && _Positive(rules.Radius)
        && _Nonnegative(rules.Reach) && _FiniteRingReach(rules.Reach + rules.Radius);

    private static bool _FiniteRingReach(float reach) => float.IsFinite(reach * reach);
    private bool _ValidCheckpoint(PlanarCheckpoint checkpoint) => _Finite(checkpoint.Spawn) && _Bounds(checkpoint.Trigger)
        && (checkpoint.Post is not {} post || (!string.IsNullOrWhiteSpace(post.Name) && _ValidPassageDepth(post.Depth) && _ValidPassageDepth(post.SpawnDepth)))
        && (Damage is not {} damage || checkpoint.Spawn.Y >= damage.FallBelow);
    private bool _ValidPassage(PlanarPassage link) => _Finite(link.Destination) && _Bounds(link.Entrance)
        && _ValidPassageActor(link.RequiredActor) && _ValidPassageDepths(link) && (Damage is not {} damage || link.Destination.Y >= damage.FallBelow);

    private bool _ValidPassageDepths(PlanarPassage link) => _ValidPassageDepth(link.EntranceDepth) && _ValidPassageDepth(link.DestinationDepth);

    private bool _ValidPassageDepth(float? depth) => depth is null || (CollisionDepth.HasValue && float.IsFinite(depth.Value));

    private bool _ValidPassageActor(string? name) => name is null
        || (!Actors.IsDefaultOrEmpty && Actors.Any(actor => string.Equals(actor.Name, name, StringComparison.Ordinal)));

    private static bool _ValidHoming(PlanarHomingRules homing) => !homing.Targets.IsDefault && homing.Targets.All(_Bounds)
        && _Positive(homing.Range, homing.Speed, homing.Rebound) && homing.LimitTicks > MINIMUM_TICKS;
    private static bool _Bounds(PlanarTriggerBounds bounds) =>
        _Finite(bounds.Min) && _Finite(bounds.Max) && bounds.Min.X <= bounds.Max.X && bounds.Min.Y <= bounds.Max.Y;
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectRequiredConstructorParameters = true,
    Converters = [typeof(PlanarVectorJson)])]
[JsonSerializable(typeof(PlanarStageDefinition))]
internal sealed partial class PlanarStageJson : JsonSerializerContext;

internal sealed class PlanarVectorJson : JsonConverter<Vector2>
{
    private const string X = "x", Y = "y";

    public override Vector2 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var point = JsonDocument.ParseValue(ref reader);
        var root = point.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("Expected a planar vector object.");

        return new(_ReadAxis(root, X), _ReadAxis(root, Y));
    }

    private static float _ReadAxis(JsonElement vector, string name)
    {
        if (!vector.TryGetProperty(name, out var number) || number.ValueKind != JsonValueKind.Number || !number.TryGetSingle(out var value))
            throw new JsonException($"Expected a numeric planar vector component {name}.");

        return value;
    }

    public override void Write(Utf8JsonWriter writer, Vector2 value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteNumber(X, value.X);
        writer.WriteNumber(Y, value.Y);
        writer.WriteEndObject();
    }
}
