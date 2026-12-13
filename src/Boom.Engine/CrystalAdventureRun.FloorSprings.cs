using System.Numerics;

namespace Boom.Remake.Engine;

public sealed partial class CrystalAdventureRun
{
    private (Vector2 Before, PlanarMotion Next, PlanarHoming? Target, bool Launched) _SpringTravel(PlanarMotionInput input,
        int actor, out PlanarFloorSpring? lastSpring)
    {
        var travel = _Travel(input, actor);
        lastSpring = _lastSpring;
        if (floorSprings.IsDefaultOrEmpty || travel.Next.Depth is not {} depth)
            return travel;

        var hit = floorSprings.Where(s => s != _lastSpring)
            .Select(s => (Spring: s, Time: s.Entry(travel.Before, travel.Next.Feet, depth))).Where(p => float.IsFinite(p.Time))
            .OrderBy(p => p.Time).Select(p => (PlanarFloorSpring?)p.Spring).FirstOrDefault();
        if (hit is not {} spring)
        {
            if (lastSpring is {} previous && !float.IsFinite(previous.Entry(travel.Next.Feet, travel.Next.Feet, depth)))
                lastSpring = null;

            return travel;
        }

        lastSpring = spring;
        var next = travel.Next with { Grounded = false, Velocity = spring.Velocity, Air = travel.Next.Air.Land() };
        return (travel.Before, next, null, false);
    }
}
