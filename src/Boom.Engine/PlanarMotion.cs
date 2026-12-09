using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[method: JsonConstructor]
public readonly record struct PlanarMotionTuning(float Speed, float Acceleration, float Gravity, float TerminalSpeed, float JumpSpeed);

[method: JsonConstructor]
public readonly record struct PlanarActor(string Name, PlanarMotionTuning Tuning, bool CanHome = true);

public readonly record struct PlanarMotionInput(float Horizontal, bool JumpPressed, bool AttackPressed = false, bool SwitchPressed = false, bool InteractPressed = false);

public readonly record struct PlanarMotion(Vector2 Feet, Vector2 Velocity, bool Grounded)
{
    private const float FULL_INPUT = 1f, STOPPED = 0f, STEP_SECONDS = 1f / FixedStepClock.STEPS_PER_SECOND;

    public PlanarMotion Step(PlanarMotionInput input, PlanarMotionTuning tuning, PlanarTerrain terrain, PlanarBody body)
    {
        var target = Math.Clamp(input.Horizontal, -FULL_INPUT, FULL_INPUT) * tuning.Speed;
        var limit = tuning.Acceleration * STEP_SECONDS;
        var horizontal = Velocity.X + Math.Clamp(target - Velocity.X, -limit, limit);
        var jump = Grounded && input.JumpPressed;
        var vertical = jump ? tuning.JumpSpeed : Velocity.Y;
        vertical = Math.Max(-tuning.TerminalSpeed, vertical - tuning.Gravity * STEP_SECONDS);
        var velocity = new Vector2(horizontal, vertical);
        var contact = terrain.Move(Feet, Feet + velocity * STEP_SECONDS, body, Grounded && !jump);
        return new(contact.Feet, _AfterContact(velocity, contact), contact.Grounded);
    }

    private static Vector2 _AfterContact(Vector2 velocity, PlanarTerrainContact contact) =>
        new(contact.HitWall ? STOPPED : velocity.X, contact.Grounded || contact.HitCeiling ? STOPPED : velocity.Y);
}
