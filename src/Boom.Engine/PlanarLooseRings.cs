using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[method: JsonConstructor]
public readonly record struct PlanarRingDropRules(int Maximum, Vector2 SpeedRange, Vector2 AngleDegrees,
    int DelayTicks, int LifetimeTicks, Vector2 CollectOffset, float Reach, float Radius);

internal readonly record struct PlanarLooseRing(Vector2 Position, Vector2 Velocity, long Start, float? Depth);

internal sealed class PlanarLooseRings(PlanarRingDropRules rules)
{
    private const int LEFT = -1, RIGHT = 1, NO_LIFETIME = 0;
    private const float STEP = 1f / FixedStepClock.STEPS_PER_SECOND, ZERO = 0f, HALF = .5f, FRICTION = .75f;
    private readonly DamageRingScatter _scatter = new(rules.Maximum, rules.SpeedRange, rules.AngleDegrees);
    private readonly LooseRingPickup _pickup = new(rules.DelayTicks, rules.LifetimeTicks, new(rules.CollectOffset, ZERO), rules.Reach + rules.Radius);

    public IEnumerable<PlanarTriggerBounds> VisibleAt(ImmutableArray<PlanarLooseRing> active, float? depth) =>
        active.Where(ring => ring.Depth == depth).Select(ring => new PlanarTriggerBounds(ring.Position - new Vector2(rules.Radius), ring.Position + new Vector2(rules.Radius)));

    public (ImmutableArray<PlanarLooseRing> Active, int Recovered) Advance(ImmutableArray<PlanarLooseRing> active, PlanarMotion player,
        long tick, bool mayCollect, PlanarTerrain terrain, PlanarMotionTuning tuning, PlanarBody body)
    {
        var contacts = active.Select(ring => _Move(ring, terrain, tuning, body))
            .Select(ring => (Ring: ring, Contact: _Pickup(ring, player, tick, mayCollect))).ToArray();
        return ([.. contacts.Where(item => item.Contact == LooseRingContact.Active).Select(item => item.Ring)],
            contacts.Count(item => item.Contact == LooseRingContact.Recovered));
    }

    public IEnumerable<PlanarLooseRing> Launch(int lost, PlanarMotion player, float horizontal, long tick, PlanarBody body)
    {
        if (rules.LifetimeTicks == NO_LIFETIME)
            return [];

        var origin = player.Feet + new Vector2(ZERO, MathF.Max(body.Height * HALF, rules.Radius));
        return _scatter.Launch(lost, horizontal < ZERO ? LEFT : RIGHT).Select(velocity => new PlanarLooseRing(origin, velocity, tick, player.Depth));
    }

    private LooseRingContact _Pickup(PlanarLooseRing ring, PlanarMotion player, long tick, bool mayCollect) =>
        _pickup.At(tick - ring.Start, new(ring.Position, ZERO), new(player.Feet, ZERO), mayCollect && ring.Depth == player.Depth);

    private PlanarLooseRing _Move(PlanarLooseRing ring, PlanarTerrain terrain, PlanarMotionTuning tuning, PlanarBody body)
    {
        var velocity = new Vector2(ring.Velocity.X, MathF.Max(-tuning.TerminalSpeed, ring.Velocity.Y - tuning.Gravity * STEP));
        var feet = ring.Position - new Vector2(ZERO, rules.Radius);
        var contact = terrain.Move(feet, feet + velocity * STEP, new(rules.Radius, rules.Radius + rules.Radius, ZERO, body.WalkableNormal), false, ring.Depth);
        var horizontal = contact.HitWall ? ZERO : velocity.X;
        return ring with { Position = contact.Feet + new Vector2(ZERO, rules.Radius), Velocity = _Bounce(velocity.Y, horizontal, contact) };
    }

    private static Vector2 _Bounce(float vertical, float horizontal, PlanarTerrainContact contact) =>
        contact.Grounded ? new(horizontal * FRICTION, -vertical * HALF) : new(horizontal, contact.HitCeiling ? ZERO : vertical);
}
