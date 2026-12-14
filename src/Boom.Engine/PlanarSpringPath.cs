using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[method: JsonConstructor]
public readonly record struct PlanarSpringLeg(Vector2 Destination, float Depth, float Speed);

[method: JsonConstructor]
public readonly record struct PlanarSpringPath(ImmutableArray<PlanarSpringLeg> Legs, Vector2 ExitVelocity);

internal readonly record struct PlanarSpringFlight(PlanarSpringPath Path, int Index)
{
    private const int NEXT = 1;
    private const float ZERO = 0f, STEP = 1f / FixedStepClock.STEPS_PER_SECOND;

    internal PlanarMotion Launch(PlanarMotion motion)
    {
        var leg = Path.Legs[Index];
        var delta = _Delta(leg, motion);
        var length = delta.Length();
        var velocity = length == ZERO ? Vector2.Zero : _XY(delta / length) * leg.Speed;
        return _Launch(motion, velocity);
    }

    internal PlanarMotion Advance(PlanarMotion motion, out PlanarSpringFlight? flight)
    {
        var leg = Path.Legs[Index];
        var delta = _Delta(leg, motion);
        var arrived = delta.Length() <= leg.Speed * STEP;
        var start = new Vector3(motion.Feet, motion.Depth.GetValueOrDefault());
        var end = arrived ? new Vector3(leg.Destination, leg.Depth) : start + Vector3.Normalize(delta) * leg.Speed * STEP;
        if (!arrived && end == start)
        {
            flight = null;
            return motion with { Velocity = Vector2.Zero };
        }

        var moved = motion with { Feet = _XY(end), Depth = end.Z, Velocity = _XY(end - start) / STEP, Grounded = false };
        flight = this;
        if (!arrived)
            return moved;

        flight = Index + NEXT < Path.Legs.Length ? this with { Index = Index + NEXT } : null;
        return flight is {} next ? next.Launch(moved) : _Launch(moved, Path.ExitVelocity);
    }

    private static PlanarMotion _Launch(PlanarMotion motion, Vector2 velocity)
    {
        var facing = Math.Abs(velocity.X) < STEP ? motion.Air.Facing : Math.Sign(velocity.X);
        return motion with { Velocity = velocity, Grounded = false, Air = motion.Air.Land() with { Facing = facing } };
    }

    private static Vector3 _Delta(PlanarSpringLeg leg, PlanarMotion motion) =>
        new(leg.Destination - motion.Feet, leg.Depth - motion.Depth.GetValueOrDefault());

    private static Vector2 _XY(Vector3 point) => new(point.X, point.Y);
}
