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
}

internal readonly record struct PlanarTriggerHit(bool Vertical, double Fraction)
{
    public bool AtOrBefore(PlanarTriggerHit other) =>
        Vertical == other.Vertical ? Fraction <= other.Fraction : !Vertical;
}

[method: JsonConstructor]
public readonly record struct AdventureClearGoal(string StageId, PlanarTriggerBounds Exit, int TargetRings, long TargetTicks);

public sealed class CrystalAdventureRun(PlanarMotion initial, PlanarMotionTuning tuning, PlanarTerrain terrain, PlanarBody body,
    SaveSlotFiles slot, AdventureClearGoal goal, ImmutableArray<PlanarTriggerBounds> pickups)
{
    private const long NEXT_TICK = 1;
    private const int FIRST = 0;
    private ImmutableHashSet<int> _collected = [];
    public PlanarMotion Motion { get; private set; } = initial;
    public long Ticks { get; private set; }
    public int Rings => _collected.Count;
    public CrystalAdventureRecord? Clear { get; private set; }

    public bool CollectedPickup(int index) => _collected.Contains(index);

    public void Step(PlanarMotionInput input)
    {
        if (Clear.HasValue)
            return;

        var next = Motion.Step(input, tuning, terrain, body);
        var tick = checked(Ticks + NEXT_TICK);
        var exit = goal.Exit.Entry(Motion.Feet, next.Feet);
        var collected = _collected.Union(Enumerable.Range(FIRST, pickups.Length)
            .Where(index => !_collected.Contains(index) && _Reached(pickups[index].Entry(Motion.Feet, next.Feet), exit)));
        if (exit.HasValue)
            Clear = CrystalAdventureJournal.RecordClear(slot, goal.StageId, collected.Count, tick, goal.TargetRings, goal.TargetTicks);

        _collected = collected;
        Motion = next;
        Ticks = tick;
    }

    private static bool _Reached(PlanarTriggerHit? pickup, PlanarTriggerHit? exit) =>
        pickup is {} hit && (exit is not {} finish || hit.AtOrBefore(finish));
}
