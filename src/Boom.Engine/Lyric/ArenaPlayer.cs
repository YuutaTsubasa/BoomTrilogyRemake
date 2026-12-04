using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public interface IArenaPlayerTerrain : IArenaTerrain
{
    Vector3 Slide(Vector3 start, Vector3 destination, float bodyHeight);
    float? Ceiling(Vector3 feet, float minimum, float maximum);
}

public readonly record struct ArenaInput(float Forward, float Side, float Turn, bool Jump = false, bool Slam = false, bool Attack = false);

public readonly record struct ArenaPlayer(Vector3 Feet, float Heading, float FallSpeed = ArenaPlayer.REST, bool Grounded = false, bool AirJumpUsed = false, bool Slamming = false)
{
    internal const float REST = 0f;
    private const float STEP = 1f / RoadChase.HERTZ, RUN_SPEED = 10f, TURN_SPEED = 2.3f, JUMP_SPEED = 9f, FALL_ACCELERATION = 25f, SLAM_SPEED = 24f;
    private const float STEP_UP = .6f, STEP_DOWN = .8f, SONIC_HEIGHT = 1.05f, HEAD = 1.45f, FULL = 1f, ZERO = 0f;

    public ArenaPlayer Move(ArenaInput input, IArenaPlayerTerrain terrain)
    {
        if (!float.IsFinite(input.Forward) || !float.IsFinite(input.Side) || !float.IsFinite(input.Turn))
            throw new ArgumentException("Arena movement axes must be finite.", nameof(input));

        var heading = Heading + Math.Clamp(input.Turn, -FULL, FULL) * TURN_SPEED * STEP;
        var forward = new Vector2(MathF.Sin(heading), MathF.Cos(heading));
        var right = new Vector2(forward.Y, -forward.X);
        var move = Math.Clamp(input.Forward, -FULL, FULL) * forward + Math.Clamp(input.Side, -FULL, FULL) * right;
        move /= Math.Max(FULL, move.Length());
        var airJump = input.Jump && !Grounded && !AirJumpUsed && !Slamming;
        var vertical = ((input.Jump && Grounded || airJump) ? JUMP_SPEED : FallSpeed) - FALL_ACCELERATION * STEP;
        var slam = Slamming || input.Slam && !Grounded;
        if (slam)
            vertical = -SLAM_SPEED;

        var height = Grounded && !input.Jump ? SONIC_HEIGHT : HEAD;
        var next = terrain.Slide(Feet, Feet + new Vector3(move * RUN_SPEED, vertical) * STEP, height);
        if (vertical > ZERO && terrain.Ceiling(next, Feet.Z + HEAD, next.Z + HEAD) is float ceiling)
        {
            next.Z = ceiling - HEAD;
            vertical = ZERO;
        }
        var floor = vertical <= ZERO ? terrain.Height(next, next.Z - (Grounded ? STEP_DOWN : ZERO), Feet.Z + STEP_UP) : null;
        if (floor is float z)
            next.Z = z;

        return new(next, heading, floor.HasValue ? ZERO : vertical, floor.HasValue, !floor.HasValue && (airJump || AirJumpUsed), !floor.HasValue && slam);
    }
}
