using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[method: JsonConstructor]
public readonly record struct PlanarTriggerBounds(Vector2 Min, Vector2 Max)
{
    private const float PLANE = 0f;

    internal PlanarTriggerHit? Entry(Vector2 previous, Vector2 resolved)
    {
        var corner = new Vector2(resolved.X, previous.Y);
        var horizontal = _Entry(previous, corner);
        if (double.IsFinite(horizontal))
            return new(false, horizontal);

        var vertical = _Entry(corner, resolved);
        return double.IsFinite(vertical) ? new(true, vertical) : null;
    }

    private double _Entry(Vector2 start, Vector2 end) =>
        SegmentBox.Entry(new(start, PLANE), new(end, PLANE), new(Min, PLANE), new(Max, PLANE));

    internal PlanarTriggerBounds Around(PlanarBody body) =>
        new(Min - new Vector2(body.Radius, body.Height), Max + new Vector2(body.Radius, PLANE));
}

internal readonly record struct PlanarTriggerHit(bool Vertical, double Fraction) : IComparable<PlanarTriggerHit>
{
    private const int SAME_POSITION = 0;
    public int CompareTo(PlanarTriggerHit other) =>
        Vertical == other.Vertical ? Fraction.CompareTo(other.Fraction) : Vertical.CompareTo(other.Vertical);

    public bool AtOrBefore(PlanarTriggerHit other) => CompareTo(other) <= SAME_POSITION;

    public Vector2 Position(Vector2 before, Vector2 after)
    {
        var corner = new Vector2(after.X, before.Y);
        return Vertical ? Vector2.Lerp(corner, after, (float)Fraction) : Vector2.Lerp(before, corner, (float)Fraction);
    }
}

[method: JsonConstructor]
public readonly record struct PlanarDamageRules(ImmutableArray<PlanarTriggerBounds> Hazards, float FallBelow, int GraceTicks, PlanarRingDropRules? RingDrops = null);

[method: JsonConstructor]
public readonly record struct PlanarCheckpoint(PlanarTriggerBounds Trigger, Vector2 Spawn);

[method: JsonConstructor]
public readonly record struct PlanarPassage(PlanarTriggerBounds Entrance, Vector2 Destination, string? RequiredActor = null, bool UseAbility = false,
    float? EntranceDepth = null, float? DestinationDepth = null)
{
    public bool Allows(string? actor, float? depth = null) => (EntranceDepth is null || EntranceDepth == depth)
        && (RequiredActor is null || string.Equals(RequiredActor, actor, StringComparison.Ordinal));
}

[method: JsonConstructor]
public readonly record struct PlanarLaunchPad(PlanarTriggerBounds Trigger, Vector2 Velocity);

[method: JsonConstructor]
public readonly record struct PlanarTreasure(string Id, PlanarTriggerBounds Bounds);

[method: JsonConstructor]
public readonly record struct AdventureClearGoal(string StageId, PlanarTriggerBounds Exit, int TargetRings, long TargetTicks, float? TeleporterDepth = null)
{
    private const float PLANE_REACH = 9f;

    internal bool CanActivate(PlanarMotion motion) => TeleporterDepth is {} depth && MathF.Abs(motion.Depth.GetValueOrDefault() - depth) < PLANE_REACH
        && Exit.Entry(motion.Feet, motion.Feet).HasValue;
}

public sealed class CrystalAdventureRun(PlanarMotion initial, PlanarMotionTuning tuning, PlanarTerrain terrain, PlanarBody body,
    SaveSlotFiles slot, AdventureClearGoal goal, ImmutableArray<PlanarTriggerBounds> pickups, PlanarDamageRules? damage = null,
    ImmutableArray<PlanarCheckpoint> checkpoints = default, string? checkpointLayout = null, PlanarHomingRules? homing = null,
    ImmutableArray<PlanarActor> actors = default, ImmutableArray<PlanarPassage> passages = default,
    ImmutableArray<PlanarTriggerBounds> shields = default, ImmutableArray<PlanarTreasure> treasures = default, ImmutableArray<PlanarLaunchPad> launchPads = default)
{
    private const long NEXT_TICK = 1;
    private const int FIRST = 0;
    private const int NEXT_ACTOR = 1;
    private const int NO_CHECKPOINT = -1;
    private const double SEGMENT_START = 0d;
    private readonly PlanarTriggerBounds[] _hazards = damage is {} rules ? rules.Hazards.Select(bounds => bounds.Around(body)).ToArray() : [];
    private readonly ImmutableArray<PlanarTriggerBounds> _treasureBounds = treasures.IsDefaultOrEmpty ? [] : [.. treasures.Select(item => item.Bounds)];
    private readonly PlanarMotion _spawn = initial with { Depth = initial.Depth ?? terrain.InitialDepth };
    private readonly PlanarLooseRings? _ringDrops = damage?.RingDrops is {} rules ? new(rules) : null;
    private ImmutableArray<PlanarLooseRing> _looseRings = [];
    private ImmutableHashSet<int> _collected = [];
    private ImmutableHashSet<int> _collectedShields = [];
    private ImmutableHashSet<int> _collectedTreasures = [];
    private long _protectedThrough;
    private PlanarHoming? _homing;
    private bool _launchPending;
    private float? _checkpointDepth;
    public PlanarMotion Motion { get; private set; } = initial with { Depth = initial.Depth ?? terrain.InitialDepth };
    public long Ticks { get; private set; }
    public int Rings { get; private set; }
    public IEnumerable<PlanarTriggerBounds> LooseRings => _ringDrops?.VisibleAt(_looseRings, Motion.Depth) ?? [];
    public int ActiveCheckpoint { get; private set; } = NO_CHECKPOINT;
    public ImmutableArray<PlanarTerrainEdge> ActiveTerrain => terrain.EdgesAt(Motion.Feet, Motion.Depth);
    public int TreasuresCollected => _collectedTreasures.Count;
    public int? HomingTarget => _homing?.Index;
    public int ActorIndex { get; private set; }
    public string? ActorName => _ActorName(ActorIndex);
    public bool Protected => Ticks < _protectedThrough;
    public bool Shielded { get; private set; }
    public CrystalAdventureRecord? Clear { get; private set; }
    public Vector2? ExitContact { get; private set; }

    public bool CollectedPickup(int index) => _collected.Contains(index);
    public bool CollectedShield(int index) => _collectedShields.Contains(index);

    public bool CollectedTreasure(int index) => _collectedTreasures.Contains(index);

    public CrystalAdventureRun RestoreCheckpoint()
    {
        if (Ticks >= NEXT_TICK || checkpointLayout is null || checkpoints.IsDefaultOrEmpty)
            return this;

        if (CrystalAdventureJournal.ReadCheckpoint(slot, goal.StageId, checkpointLayout) is not {} saved || !_Valid(saved))
            return this;

        ActiveCheckpoint = saved.Index;
        _checkpointDepth = saved.Depth ?? _spawn.Depth;
        Motion = _CheckpointSpawn(saved.Index, _checkpointDepth);
        Ticks = saved.Ticks;
        Rings = saved.Rings;
        ActorIndex = saved.Actor;
        _collected = saved.Collected.ToImmutableHashSet();
        _collectedShields = (saved.CollectedShields ?? []).ToImmutableHashSet();
        _collectedTreasures = (saved.CollectedTreasures ?? []).ToImmutableHashSet();
        Shielded = saved.Shielded;
        return this;
    }

    private bool _Valid(CrystalCheckpointSave saved)
    {
        if (saved.Index < FIRST || saved.Index >= checkpoints.Length || saved.Ticks < NEXT_TICK || saved.Ticks >= long.MaxValue - int.MaxValue)
            return false;

        if (saved.Depth is {} depth && (!float.IsFinite(depth) || !_spawn.Depth.HasValue))
            return false;

        var actorCount = actors.IsDefaultOrEmpty ? NEXT_ACTOR : actors.Length;
        if (saved.Actor < FIRST || saved.Actor >= actorCount)
            return false;

        return saved.Collected is {} collected && saved.Rings >= FIRST && saved.Rings <= collected.Length
            && _ValidIndices(collected, pickups.Length) && _ValidShields(saved)
            && _ValidIndices(saved.CollectedTreasures ?? [], _treasureBounds.Length);
    }

    private bool _ValidShields(CrystalCheckpointSave saved)
    {
        var collected = saved.CollectedShields ?? [];
        var count = shields.IsDefault ? FIRST : shields.Length;
        return (!saved.Shielded || collected.Length > FIRST) && _ValidIndices(collected, count);
    }

    private static bool _ValidIndices(int[] collected, int count) =>
        collected.All(index => index >= FIRST && index < count) && collected.Distinct().Count() == collected.Length;

    public void Step(PlanarMotionInput input)
    {
        if (Clear.HasValue)
            return;

        var tick = checked(Ticks + NEXT_TICK);
        if (input.InteractPressed && goal.CanActivate(Motion))
        {
            _RecordClear(Motion.Feet, Motion.Feet, new(false, SEGMENT_START), Rings, tick, _collectedTreasures);
            Ticks = tick;
            return;
        }

        _StepMovement(input, tick);
    }

    private void _StepMovement(PlanarMotionInput input, long tick)
    {
        var actor = input.SwitchPressed && !actors.IsDefaultOrEmpty ? (ActorIndex + NEXT_ACTOR) % actors.Length : ActorIndex;
        var (before, next, homingTarget, launched) = _Travel(input, actor);
        var hit = _Hazard(before, next.Feet, tick);
        var fall = _Fall(before.Y, next.Feet.Y);
        var exit = goal.TeleporterDepth.HasValue ? null : goal.Exit.Entry(before, next.Feet);
        var first = _Earlier(exit, _Earlier(hit, fall));
        var checkpoint = _Checkpoint(before, next, first);
        var collected = _Collect(_collected, pickups, before, next.Feet, first);
        var collectedShields = _Collect(_collectedShields, shields, before, next.Feet, first);
        var collectedTreasures = _Collect(_collectedTreasures, _treasureBounds, before, next.Feet, first);
        var shielded = Shielded || collectedShields.Count > _collectedShields.Count;
        var rings = checked(Rings + (collected.Count - _collected.Count));
        var fell = fall.HasValue && fall == first;
        var hurt = hit.HasValue && hit == first;
        var loose = fell ? [] : _AdvanceRings(before, next, first, tick, hurt, shielded, ref rings);
        if (fell)
            next = _Respawn(checkpoint, ref rings);
        else if (hurt)
            next = _Hurt(hit.GetValueOrDefault(), before, next, checkpoint, shielded, ref rings);
        else if (exit is {} finish)
            _RecordClear(before, next.Feet, finish, rings, tick, collectedTreasures);

        var damaged = fell || hurt;
        shielded = shielded && !damaged;
        if (_NewCheckpointLayout(checkpoint.Index) is {} layout)
            CrystalAdventureJournal.WriteCheckpoint(slot, goal.StageId,
                new(layout, checkpoint.Index, tick, rings, collected.Order().ToArray(), actor, collectedShields.Order().ToArray(), shielded, collectedTreasures.Order().ToArray(), checkpoint.Depth));

        if (damaged)
            _Protect(tick);

        _KeepTravelState(damaged || Clear.HasValue, homingTarget, launched);
        Rings = rings;
        _looseRings = loose;
        ActorIndex = actor;
        ActiveCheckpoint = checkpoint.Index;
        _checkpointDepth = checkpoint.Depth;
        _collected = collected;
        _collectedShields = collectedShields;
        _collectedTreasures = collectedTreasures;
        Shielded = shielded;
        Motion = next;
        Ticks = tick;
    }

    private ImmutableArray<PlanarLooseRing> _AdvanceRings(Vector2 before, PlanarMotion next, PlanarTriggerHit? first, long tick, bool hurt, bool shielded, ref int rings)
    {
        if (_ringDrops is not {} drops)
            return [];

        if (hurt && !shielded && rings == FIRST)
            return [];

        var at = next with { Feet = first?.Position(before, next.Feet) ?? next.Feet };
        var (active, recovered) = drops.Advance(_looseRings, at, tick, !hurt, terrain, tuning, body);
        rings = checked(rings + recovered);
        return hurt && !shielded ? [.. active, .. drops.Launch(rings, at, next.Velocity.X, tick, body)] : active;
    }

    private void _RecordClear(Vector2 before, Vector2 after, PlanarTriggerHit finish, int rings, long tick, ImmutableHashSet<int> collectedTreasures)
    {
        Clear = CrystalAdventureJournal.RecordClear(slot, goal.StageId, rings, tick, goal.TargetRings, goal.TargetTicks, checkpointLayout,
            collectedTreasures.Order().Select(index => treasures[index].Id));
        ExitContact = _ContactPoint(goal.Exit, finish, before, after);
    }

    private void _KeepTravelState(bool stopped, PlanarHoming? target, bool launched)
    {
        _homing = stopped ? null : target;
        _launchPending = !stopped && launched;
    }

    private string? _NewCheckpointLayout(int checkpoint) => !Clear.HasValue && checkpoint > ActiveCheckpoint ? checkpointLayout : null;

    private static ImmutableHashSet<int> _Collect(ImmutableHashSet<int> collected,
        ImmutableArray<PlanarTriggerBounds> pickups, Vector2 before, Vector2 after, PlanarTriggerHit? cutoff) =>
        pickups.IsDefaultOrEmpty ? collected : collected.Union(Enumerable.Range(FIRST, pickups.Length)
            .Where(index => !collected.Contains(index) && _Reached(pickups[index].Entry(before, after), cutoff)));

    private (Vector2 Before, PlanarMotion Next, PlanarHoming? Target, bool Launched) _Travel(PlanarMotionInput input, int actor)
    {
        if (_Passage(input, actor) is {} link)
            return _Arrive(link.Destination, link.DestinationDepth ?? Motion.Depth);

        var (next, target) = _Move(input, actor);
        return _Launch(Motion.Feet, next, Motion.Grounded) is {} launched ? (Motion.Feet, launched, null, true) : (Motion.Feet, next, target, false);
    }

    private (Vector2 Before, PlanarMotion Next, PlanarHoming? Target, bool Launched) _Arrive(Vector2 feet, float? depth)
    {
        var arrival = new PlanarMotion(feet, Vector2.Zero, _Supported(feet, depth), depth);
        return _Launch(feet, arrival, enterAtStart: true) is {} launched ? (feet, launched, null, true) : (feet, arrival, null, false);
    }

    private PlanarMotion? _Launch(Vector2 before, PlanarMotion next, bool enterAtStart)
    {
        if (launchPads.IsDefaultOrEmpty)
            return null;

        return launchPads.Where(pad => enterAtStart || !pad.Trigger.Entry(before, before).HasValue)
            .Select(pad => (Pad: pad, Hit: pad.Trigger.Entry(before, next.Feet)))
            .Where(contact => contact.Hit.HasValue).OrderBy(contact => contact.Hit)
            .Select(contact => (PlanarMotion?)(next with
            {
                Feet = _ContactPoint(contact.Pad.Trigger, contact.Hit.GetValueOrDefault(), before, next.Feet),
                Velocity = contact.Pad.Velocity,
                Grounded = false
            }))
            .FirstOrDefault();
    }

    private static Vector2 _ContactPoint(PlanarTriggerBounds trigger, PlanarTriggerHit hit, Vector2 before, Vector2 after)
    {
        if (hit.Fraction == SEGMENT_START)
            return hit.Position(before, after);

        return hit.Vertical
            ? new(after.X, after.Y > before.Y ? trigger.Min.Y : trigger.Max.Y)
            : new(after.X > before.X ? trigger.Min.X : trigger.Max.X, before.Y);
    }

    private PlanarPassage? _Passage(PlanarMotionInput input, int actor)
    {
        if (passages.IsDefaultOrEmpty || (!input.InteractPressed && !input.AttackPressed))
            return null;

        var name = _ActorName(actor);
        var feet = Motion.Feet;
        return passages.Where(link => (link.UseAbility ? input.AttackPressed : input.InteractPressed)
            && link.Allows(name, Motion.Depth) && link.Entrance.Entry(feet, feet).HasValue).Cast<PlanarPassage?>().FirstOrDefault();
    }

    private string? _ActorName(int index) => actors.IsDefaultOrEmpty ? null : actors[index].Name;

    private (PlanarMotion Motion, PlanarHoming? Target) _Move(PlanarMotionInput input, int actor)
    {
        var profile = actors.IsDefaultOrEmpty ? (PlanarActor?)null : actors[actor];
        var movement = profile?.Tuning ?? tuning;
        if (_launchPending)
            return (Motion.Step(input, movement, terrain, body, profile?.Glide, preserveHorizontal: true), null);

        if (homing is not {} rules || profile?.CanHome == false)
            return (Motion.Step(input, movement, terrain, body, profile?.Glide), null);

        var target = actor == ActorIndex ? _homing : null;
        if (!target.HasValue && input.AttackPressed && !Motion.Grounded && !_Supported(Motion.Feet, Motion.Depth))
            target = PlanarHoming.Acquire(Motion.Feet, rules);

        return target is {} current ? current.Step(Motion, rules, terrain, body) : (Motion.Step(input, movement, terrain, body, profile?.Glide), null);
    }

    private bool _Supported(Vector2 feet, float? depth) => terrain.Move(feet, feet, body, grounded: false, depth: depth).Grounded;

    private PlanarTriggerHit? _Hazard(Vector2 before, Vector2 after, long tick)
    {
        if (tick <= _protectedThrough)
            return null;

        return _hazards.Select(bounds => bounds.Entry(before, after)).Min();
    }

    private PlanarTriggerHit? _Fall(float before, float after)
    {
        if (damage is not {} rules || after >= rules.FallBelow)
            return null;

        var fraction = before <= rules.FallBelow ? SEGMENT_START : ((double)rules.FallBelow - before) / ((double)after - before);
        return new(true, fraction);
    }

    private (int Index, float? Depth) _Checkpoint(Vector2 before, PlanarMotion next, PlanarTriggerHit? cutoff)
    {
        if (checkpoints.IsDefaultOrEmpty)
            return (ActiveCheckpoint, _checkpointDepth);

        var index = Enumerable.Range(FIRST, checkpoints.Length)
            .Where(candidate => candidate > ActiveCheckpoint && _Reached(checkpoints[candidate].Trigger.Entry(before, next.Feet), cutoff))
            .LastOrDefault(ActiveCheckpoint);
        return (index, index == ActiveCheckpoint ? _checkpointDepth : next.Depth);
    }

    private PlanarMotion _Hurt(PlanarTriggerHit hit, Vector2 before, PlanarMotion next, (int Index, float? Depth) checkpoint, bool shielded, ref int rings)
    {
        if (!shielded && rings == FIRST)
            return _Respawn(checkpoint, ref rings);

        if (!shielded)
            rings = FIRST;

        var feet = hit.Position(before, next.Feet);
        var grounded = !hit.Vertical && _Supported(feet, next.Depth);
        return next with { Feet = feet, Velocity = Vector2.Zero, Grounded = grounded };
    }

    private PlanarMotion _Respawn((int Index, float? Depth) checkpoint, ref int rings)
    {
        rings = FIRST;
        return _CheckpointSpawn(checkpoint.Index, checkpoint.Depth);
    }

    private PlanarMotion _CheckpointSpawn(int checkpoint, float? depth)
    {
        if (checkpoint == NO_CHECKPOINT)
            return _spawn with { Velocity = Vector2.Zero };

        var feet = checkpoints[checkpoint].Spawn;
        return new(feet, Vector2.Zero, _Supported(feet, depth), depth);
    }

    private void _Protect(long tick) => _protectedThrough = checked(tick + damage.GetValueOrDefault().GraceTicks);

    private static PlanarTriggerHit? _Earlier(PlanarTriggerHit? a, PlanarTriggerHit? b) =>
        a is {} first && (b is not {} second || first.AtOrBefore(second)) ? a : b;

    private static bool _Reached(PlanarTriggerHit? pickup, PlanarTriggerHit? exit) =>
        pickup is {} hit && (exit is not {} finish || hit.AtOrBefore(finish));
}
