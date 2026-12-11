using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[method: JsonConstructor]
public readonly record struct PlanarHomingRules(float Range, float Speed, float Rebound, int LimitTicks, ImmutableArray<PlanarTriggerBounds> Targets);

internal readonly record struct PlanarHoming(int Index, int Remaining)
{
    private const int FIRST = 0, ONE_STEP = 1;
    private const float HALF = .5f, ZERO = 0f, STEP_SECONDS = 1f / FixedStepClock.STEPS_PER_SECOND;

    public static PlanarHoming? Acquire(Vector2 feet, PlanarHomingRules rules) => Enumerable.Range(FIRST, rules.Targets.Length)
        .Select(index => (Index: index, Distance: Vector2.Distance(feet, _Center(rules.Targets[index]))))
        .Where(candidate => candidate.Distance <= rules.Range).OrderBy(candidate => candidate.Distance)
        .Select(candidate => (PlanarHoming?)new PlanarHoming(candidate.Index, rules.LimitTicks)).FirstOrDefault();

    public (PlanarMotion Motion, PlanarHoming? Target) Step(PlanarMotion motion, PlanarHomingRules rules, PlanarTerrain terrain, PlanarBody body)
    {
        var target = rules.Targets[Index];
        var delta = _Center(target) - motion.Feet;
        var distance = delta.Length();
        var proposed = distance > ZERO ? motion.Feet + delta * MathF.Min(STEP_SECONDS * rules.Speed / distance, ONE_STEP) : motion.Feet;
        var contact = terrain.Move(motion.Feet, proposed, body, grounded: false, depth: motion.Depth);
        if (target.Entry(motion.Feet, contact.Feet) is {} hit)
            return (motion with { Feet = hit.Position(motion.Feet, contact.Feet), Velocity = new(ZERO, rules.Rebound), Grounded = false,
                Air = motion.Air.Interrupt() with { DoubleJumped = false } }, null);

        if (contact.HitWall || contact.HitCeiling || contact.Grounded || Remaining <= ONE_STEP)
            return (motion with { Feet = contact.Feet, Velocity = Vector2.Zero, Grounded = contact.Grounded, Air = motion.Air.Contact(contact) }, null);

        return (motion with { Feet = contact.Feet, Velocity = Vector2.Zero, Grounded = false }, this with { Remaining = Remaining - ONE_STEP });
    }

    private static Vector2 _Center(PlanarTriggerBounds target) => Vector2.Lerp(target.Min, target.Max, HALF);
}
