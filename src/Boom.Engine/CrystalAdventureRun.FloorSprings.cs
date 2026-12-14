using System.Numerics;

namespace Boom.Remake.Engine;

public sealed partial class CrystalAdventureRun
{
    private (Vector2 Before, PlanarMotion Next, PlanarHoming? Target, bool Launched) _SpringTravel(PlanarMotionInput input,
        int actor, out PlanarFloorSpring? lastSpring, out PlanarSpringFlight? flight)
    {
        lastSpring = _lastSpring;
        flight = null;
        var passage = _Passage(input, actor);
        if (passage is null && _springFlight is {} active)
            return (Motion.Feet, active.Advance(Motion, out flight), null, false);

        var travel = _Travel(input, actor, passage);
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
        if (spring.Path is {} path)
        {
            var start = new PlanarSpringFlight(path, FIRST);
            flight = start;
            return (travel.Before, start.Launch(travel.Next), null, false);
        }

        var next = travel.Next with { Grounded = false, Velocity = spring.Velocity, Air = travel.Next.Air.Land() };
        return (travel.Before, next, null, false);
    }
}
