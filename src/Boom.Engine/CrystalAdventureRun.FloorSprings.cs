using System.Numerics;

namespace Boom.Remake.Engine;

public sealed partial class CrystalAdventureRun
{
    private (Vector2 Before, PlanarMotion Next, PlanarHoming? Target, bool Launched) _SpringTravel(PlanarMotionInput input, int actor)
    {
        var travel = _Travel(input, actor);
        if (_FloorSpring(travel.Before, travel.Next) is not {} spring)
            return travel;

        var next = travel.Next with { Grounded = false, Velocity = spring.Velocity, Air = travel.Next.Air.Land() };
        return (travel.Before, next, null, false);
    }

    private PlanarFloorSpring? _FloorSpring(Vector2 before, PlanarMotion next)
    {
        if (floorSprings.IsDefaultOrEmpty || next.Depth is not {} depth)
            return null;

        var hit = floorSprings.Where(s => s != _lastSpring)
            .Select(s => (Spring: s, Time: s.Entry(before, next.Feet, depth))).Where(p => float.IsFinite(p.Time))
            .OrderBy(p => p.Time).Select(p => (PlanarFloorSpring?)p.Spring).FirstOrDefault();
        if (hit.HasValue || (_lastSpring is {} previous && !float.IsFinite(previous.Entry(next.Feet, next.Feet, depth))))
            _lastSpring = hit;

        return hit;
    }
}
