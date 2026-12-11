using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[method: JsonConstructor]
public readonly record struct PlanarAirActions(float DoubleJumpSpeed, float HorizontalSpeed, float HorizontalSeconds, int HorizontalCount,
    float UpSpeed, float DownSpeed, float VerticalSeconds, int VerticalCount, float RetainedSpeed)
{
    private const int ZERO = 0;
    public bool Valid() => _Positive(DoubleJumpSpeed) && _Positive(HorizontalSpeed) && _Positive(HorizontalSeconds) && HorizontalCount >= ZERO
        && _Positive(UpSpeed) && _Positive(-DownSpeed) && _Positive(VerticalSeconds) && VerticalCount >= ZERO && _Positive(RetainedSpeed);

    private static bool _Positive(float value) => float.IsFinite(value) && value > ZERO;
}

public readonly record struct PlanarAirState(int Facing, int Axis, float Seconds, int HorizontalUsed, int VerticalUsed, bool DoubleJumped)
{
    private const int ZERO = 0, RIGHT = 1, ONE_CHARGE = 1;
    private const float STEP = 1f / FixedStepClock.STEPS_PER_SECOND;

    internal (PlanarAirState State, Vector2 Velocity) Move(PlanarMotion motion, PlanarMotionInput input, PlanarMotionTuning tuning,
        PlanarAirActions rules, Vector2 walking)
    {
        var facing = input.Horizontal == ZERO ? _LastFacing() : Math.Sign(input.Horizontal);
        var jumped = !motion.Grounded && input.JumpPressed && !DoubleJumped;
        var state = _Advance(motion, input, rules) with { Facing = facing, DoubleJumped = DoubleJumped || jumped };
        if (state.Seconds > ZERO)
            return (state, state._Impulse(rules));

        var velocity = walking;
        if (jumped)
            velocity.Y = rules.DoubleJumpSpeed - tuning.Gravity * STEP;
        if (Seconds > ZERO && Axis == ZERO)
            velocity.X = facing * tuning.Speed;
        if (Seconds > ZERO && Axis != ZERO)
        {
            var previous = jumped ? rules.DoubleJumpSpeed : motion.Velocity.Y;
            velocity.Y = Math.Max(-tuning.TerminalSpeed, Math.Clamp(previous, -rules.RetainedSpeed, rules.RetainedSpeed) - tuning.Gravity * STEP);
        }

        return (state, velocity);
    }

    private int _LastFacing() => Facing == ZERO ? RIGHT : Facing;

    private Vector2 _Impulse(PlanarAirActions rules) => Axis == ZERO ? new(Facing * rules.HorizontalSpeed, ZERO)
        : new(ZERO, Axis > ZERO ? rules.UpSpeed : rules.DownSpeed);

    private PlanarAirState _Advance(PlanarMotion motion, PlanarMotionInput input, PlanarAirActions rules)
    {
        var axis = Math.Sign(input.Vertical);
        if (!motion.Grounded && input.AttackPressed)
        {
            if (axis == ZERO && HorizontalUsed < rules.HorizontalCount)
                return this with { Axis = ZERO, Seconds = rules.HorizontalSeconds, HorizontalUsed = HorizontalUsed + ONE_CHARGE };

            if (axis != ZERO && VerticalUsed < rules.VerticalCount)
                return this with { Axis = axis, Seconds = rules.VerticalSeconds, VerticalUsed = VerticalUsed + ONE_CHARGE };
        }

        return this with { Seconds = Math.Max(ZERO, Seconds - STEP) };
    }

    internal PlanarAirState Contact(PlanarTerrainContact contact)
    {
        if (contact.Grounded)
            return Land();

        return contact.HitCeiling && Axis > ZERO ? this with { Seconds = ZERO, Axis = ZERO } : this;
    }

    internal PlanarAirState Interrupt() => this with { Seconds = ZERO, Axis = ZERO };
    internal PlanarAirState Land() => new(Facing, ZERO, ZERO, ZERO, ZERO, false);
}
