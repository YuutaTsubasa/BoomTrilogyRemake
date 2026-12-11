using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[method: JsonConstructor]
public readonly record struct PlanarMotionTuning(float Speed, float Acceleration, float Gravity, float TerminalSpeed, float JumpSpeed, PlanarAirActions? AirActions = null);

[method: JsonConstructor]
public readonly record struct PlanarGlide(float GravityScale, float FallSpeed);

[method: JsonConstructor]
public readonly record struct PlanarActor(string Name, PlanarMotionTuning Tuning, bool CanHome = true, PlanarGlide? Glide = null);

public readonly record struct PlanarMotionInput(float Horizontal, bool JumpPressed, bool AttackPressed = false, bool SwitchPressed = false, bool InteractPressed = false,
    bool AbilityHeld = false, float Vertical = PlanarMotionInput.NEUTRAL)
{
    internal const float NEUTRAL = 0f;
}

public readonly record struct PlanarMotion(Vector2 Feet, Vector2 Velocity, bool Grounded, float? Depth = null, PlanarAirState Air = default)
{
    private const float FULL_INPUT = 1f, STOPPED = 0f, STEP_SECONDS = 1f / FixedStepClock.STEPS_PER_SECOND;

    public PlanarMotion Step(PlanarMotionInput input, PlanarMotionTuning tuning, PlanarTerrain terrain, PlanarBody body, PlanarGlide? glide = null,
        bool preserveHorizontal = false)
    {
        var target = Math.Clamp(input.Horizontal, -FULL_INPUT, FULL_INPUT) * tuning.Speed;
        var limit = tuning.Acceleration * STEP_SECONDS;
        var horizontal = preserveHorizontal ? Velocity.X : Velocity.X + Math.Clamp(target - Velocity.X, -limit, limit);
        var jump = Grounded && input.JumpPressed;
        var rise = jump ? tuning.JumpSpeed : Velocity.Y;
        var velocity = new Vector2(horizontal, _Fall(rise, tuning, input.AbilityHeld ? glide : null));
        var air = default(PlanarAirState);
        if (tuning.AirActions is {} actions && !preserveHorizontal)
            (air, velocity) = Air.Move(this, input, tuning, actions, velocity);
        var contact = terrain.Move(Feet, Feet + velocity * STEP_SECONDS, body, Grounded && !jump, Depth);
        return this with { Feet = contact.Feet, Velocity = _AfterContact(velocity, contact), Grounded = contact.Grounded, Air = air.Contact(contact) };
    }

    private static float _Fall(float vertical, PlanarMotionTuning tuning, PlanarGlide? glide)
    {
        var gravity = tuning.Gravity * STEP_SECONDS;
        var next = vertical - gravity;
        if (next < STOPPED && glide is {} active)
            return Math.Clamp(vertical - gravity * active.GravityScale, -active.FallSpeed, STOPPED);

        return Math.Max(-tuning.TerminalSpeed, next);
    }

    private static Vector2 _AfterContact(Vector2 velocity, PlanarTerrainContact contact) =>
        new(contact.HitWall ? STOPPED : velocity.X, contact.Grounded || contact.HitCeiling ? STOPPED : velocity.Y);
}
