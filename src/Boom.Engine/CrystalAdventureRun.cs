using System.Numerics;

namespace Boom.Remake.Engine;

public readonly record struct PlanarExit(Vector2 Min, Vector2 Max)
{
    private const float PLANE = 0f;

    public bool Reached(Vector2 previous, Vector2 resolved)
    {
        var corner = new Vector2(resolved.X, previous.Y);
        return _Crosses(previous, corner) || _Crosses(corner, resolved);
    }

    private bool _Crosses(Vector2 start, Vector2 end) =>
        float.IsFinite(SegmentBox.Entry(new(start, PLANE), new(end, PLANE), new(Min, PLANE), new(Max, PLANE)));
}

public readonly record struct AdventureClearGoal(string StageId, PlanarExit Exit, int TargetRings, long TargetTicks);

public sealed class CrystalAdventureRun(PlanarMotion initial, PlanarMotionTuning tuning, PlanarTerrain terrain, PlanarBody body,
    SaveSlotFiles slot, AdventureClearGoal goal)
{
    private const long NEXT_TICK = 1;
    public PlanarMotion Motion { get; private set; } = initial;
    public long Ticks { get; private set; }
    public CrystalAdventureRecord? Clear { get; private set; }

    public void Step(PlanarMotionInput input, int rings)
    {
        if (Clear.HasValue)
            return;

        ArgumentOutOfRangeException.ThrowIfNegative(rings);
        var next = Motion.Step(input, tuning, terrain, body);
        var tick = checked(Ticks + NEXT_TICK);
        if (goal.Exit.Reached(Motion.Feet, next.Feet))
            Clear = CrystalAdventureJournal.RecordClear(slot, goal.StageId, rings, tick, goal.TargetRings, goal.TargetTicks);

        Motion = next;
        Ticks = tick;
    }
}
