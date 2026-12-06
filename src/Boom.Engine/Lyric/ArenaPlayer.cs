using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public interface IArenaPlayerTerrain : IArenaTerrain
{
    Vector3 Slide(Vector3 start, Vector3 destination, float bodyHeight);
    float? Ceiling(Vector3 feet, float minimum, float maximum);
    ClimbHold? ClimbableWall(Vector3 origin, Vector3 ray) => null;
}

public readonly record struct ArenaInput(float Forward, float Side, float Turn, bool Jump, bool Slam, bool Attack, bool HoldJump, bool NextHero)
{
    public static ArenaInput Stick(float forward, float side, float turn) => new(forward, side, turn, false, false, false, false, false);
}

public readonly partial record struct ArenaPlayer(Vector3 Feet, float Heading, float FallSpeed, bool Grounded, bool AirJumpUsed, bool Slamming,
    LyricHero Hero, bool TripleJumpUsed, bool Gliding, ClimbHold? Climbing)
{
    private readonly record struct Stride(float Heading, Vector2 Move, float Vertical, LyricHero Hero, bool AirJump, bool Slam, bool Gliding);
    internal const float REST = 0f;
    public const float GRAVITY = 23f, JUMP_HEIGHT = 2f, AIR_JUMP_HEIGHT = 1.5f, RUN_SPEED = 7.5f, GLIDE_DESCENT = -2.85f;
    private const int NEXT = 1;
    private static readonly int HEROES = Enum.GetValues<LyricHero>().Length;
    private const float STEP = 1f / RoadChase.HERTZ, TURN_SPEED = 2.3f, SLAM_SPEED = 24f, TWICE = 2f;
    public static readonly float JUMP_SPEED = MathF.Sqrt(TWICE * GRAVITY * JUMP_HEIGHT), AIR_JUMP_SPEED = MathF.Sqrt(TWICE * GRAVITY * AIR_JUMP_HEIGHT);
    private const float STEP_UP = .6f, STEP_DOWN = .8f, SONIC_HEIGHT = 1.05f, HEAD = 1.45f, FULL = 1f, ZERO = 0f;

    public static ArenaPlayer Standing(Vector3 feet, float heading, LyricHero hero) =>
        new(feet, heading, REST, false, false, false, hero, false, false, null);

    public ArenaPlayer Move(ArenaInput input, IArenaPlayerTerrain terrain)
    {
        if (!float.IsFinite(input.Forward) || !float.IsFinite(input.Side) || !float.IsFinite(input.Turn))
            throw new ArgumentException("Arena movement axes must be finite.", nameof(input));

        if (Climbing is {} hold)
            return _Climb(hold, input, terrain);

        var heading = Heading + Math.Clamp(input.Turn, -FULL, FULL) * TURN_SPEED * STEP;
        var move = _Steer(heading, input);
        var hero = input.NextHero ? (LyricHero)(((int)Hero + NEXT) % HEROES) : Hero;
        var airJump = _AirJump(input, hero);
        var vertical = _Launch(input, airJump) - GRAVITY * STEP;
        var slam = Slamming || input.Slam && !Grounded;
        if (hero == LyricHero.Knuckles && !slam && !input.Jump && _Attach(move, terrain) is {} wall)
            return _Hold(Feet, wall, hero);

        var gliding = hero == LyricHero.Tails && input.HoldJump && !slam && !Grounded && vertical < GLIDE_DESCENT;
        if (gliding)
            vertical = GLIDE_DESCENT;
        if (slam)
            vertical = -SLAM_SPEED;

        return _Fall(input, terrain, new(heading, move, vertical, hero, airJump, slam, gliding));
    }

    private static Vector2 _Steer(float heading, ArenaInput input)
    {
        var forward = new Vector2(MathF.Sin(heading), MathF.Cos(heading));
        var right = new Vector2(forward.Y, -forward.X);
        var move = Math.Clamp(input.Forward, -FULL, FULL) * forward + Math.Clamp(input.Side, -FULL, FULL) * right;
        return move / Math.Max(FULL, move.Length());
    }

    private bool _AirJump(ArenaInput input, LyricHero hero)
    {
        var amy = hero == LyricHero.Amy;
        return input.Jump && !Grounded && (!AirJumpUsed || amy && !TripleJumpUsed) && !Slamming;
    }

    private float _Launch(ArenaInput input, bool airJump) => input.Jump && Grounded
        ? JUMP_SPEED
        : airJump
            ? AIR_JUMP_SPEED
            : FallSpeed;

    private ArenaPlayer _Fall(ArenaInput input, IArenaPlayerTerrain terrain, Stride stride)
    {
        var vertical = stride.Vertical;
        var height = Grounded && !input.Jump ? SONIC_HEIGHT : HEAD;
        var next = terrain.Slide(Feet, Feet + new Vector3(stride.Move * RUN_SPEED, vertical) * STEP, height);
        if (vertical > ZERO && terrain.Ceiling(next, Feet.Z + HEAD, next.Z + HEAD) is float ceiling)
        {
            next.Z = ceiling - HEAD;
            vertical = ZERO;
        }

        var floor = vertical <= ZERO ? terrain.Height(next, next.Z - (Grounded ? STEP_DOWN : ZERO), Feet.Z + STEP_UP) : null;
        if (floor is float z)
            next.Z = z;

        return _Settle(next, vertical, floor.HasValue, stride);
    }

    private ArenaPlayer _Settle(Vector3 next, float vertical, bool landed, Stride stride) =>
        new(next, stride.Heading, landed ? ZERO : vertical, landed, !landed && (stride.AirJump || AirJumpUsed), !landed && stride.Slam,
            stride.Hero, !landed && (TripleJumpUsed || stride.AirJump && AirJumpUsed), !landed && stride.Gliding, null);
}
