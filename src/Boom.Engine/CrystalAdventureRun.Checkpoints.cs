using System.Collections.Immutable;
using System.Numerics;

namespace Boom.Remake.Engine;

public sealed partial class CrystalAdventureRun
{
    private ImmutableHashSet<int> _Visit(int index) => index == NO_CHECKPOINT ? _visited : _visited.Add(index);

    private (int Index, float? Depth) _Checkpoint(Vector2 before, PlanarMotion next, PlanarTriggerHit? cutoff)
    {
        if (checkpoints.IsDefaultOrEmpty)
            return (ActiveCheckpoint, _checkpointDepth);

        var feet = cutoff?.Position(before, next.Feet) ?? next.Feet;
        var post = Enumerable.Range(FIRST, checkpoints.Length).FirstOrDefault(i => !_visited.Contains(i) && checkpoints[i].Post is {} item
            && CrystalPropReach.OnPlane(next.Depth, item.Depth) && checkpoints[i].Trigger.Entry(feet, feet).HasValue, NO_CHECKPOINT);
        if (post != NO_CHECKPOINT)
            return (post, checkpoints[post].Post.GetValueOrDefault().SpawnDepth);

        var lastOrdered = _visited.Where(i => checkpoints[i].Post is null).DefaultIfEmpty(NO_CHECKPOINT).Max();
        var index = Enumerable.Range(FIRST, checkpoints.Length)
            .Where(candidate => checkpoints[candidate].Post is null && candidate > lastOrdered
                && _Reached(checkpoints[candidate].Trigger.Entry(before, next.Feet), cutoff))
            .LastOrDefault(ActiveCheckpoint);
        return (index, index == ActiveCheckpoint ? _checkpointDepth : next.Depth);
    }
}
