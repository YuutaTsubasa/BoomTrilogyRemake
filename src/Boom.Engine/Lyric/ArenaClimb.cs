using System.Numerics;

namespace Boom.Remake.Engine.Lyric;

public readonly record struct ClimbHold(Vector3 Point, Vector3 Normal);

public readonly partial record struct ArenaPlayer
{
    public const float CLIMB_REACH = .6f, CLIMB_HAND_HEIGHT = .75f, CLIMB_MIN_INPUT = .1f, CLIMB_MAX_ATTACH_DEGREES = 60f;
    public const float CLIMB_STRIDE = 2.5f, CLIMB_ANIMATION_RATE = 30f, CLIMB_UP_FRAMES = 29f, CLIMB_SIDE_FRAMES = 25f;
    public const float CLIMB_UP_SPEED = CLIMB_STRIDE * CLIMB_ANIMATION_RATE / CLIMB_UP_FRAMES, CLIMB_SIDE_SPEED = CLIMB_STRIDE * CLIMB_ANIMATION_RATE / CLIMB_SIDE_FRAMES;

    private ClimbHold? _Attach(Vector2 move, IArenaPlayerTerrain terrain)
    {
        if (move.Length() < CLIMB_MIN_INPUT)
            return null;

        var direction = new Vector3(Vector2.Normalize(move), ZERO);
        return terrain.ClimbableWall(Feet + Vector3.UnitZ * CLIMB_HAND_HEIGHT, direction * CLIMB_REACH) is {} wall
            && _Inward(wall) is var inward && Vector3.Dot(inward, direction) >= MathF.Cos(float.DegreesToRadians(CLIMB_MAX_ATTACH_DEGREES)) ? wall : null;
    }

    private ArenaPlayer _Climb(ClimbHold hold, ArenaInput input, IArenaPlayerTerrain terrain)
    {
        var inward = _Inward(hold);
        if (input.Jump || input.NextHero)
            return new ArenaPlayer(Feet, Heading, FallSpeed: input.Jump ? JUMP_SPEED : ZERO, Grounded: false, AirJumpUsed: false, Slamming: false,
                Hero: input.NextHero ? (LyricHero)(((int)Hero + NEXT) % HEROES) : Hero, TripleJumpUsed: false, Gliding: false, Climbing: null);

        var right = new Vector3(inward.Y, -inward.X, ZERO);
        var climb = Math.Clamp(input.Forward, -FULL, FULL) * CLIMB_UP_SPEED * STEP;
        var next = Feet + Vector3.UnitZ * climb + right * (Math.Clamp(input.Side, -FULL, FULL) * CLIMB_SIDE_SPEED * STEP);
        if (climb < ZERO && terrain.Height(next, next.Z, Feet.Z) is float floor)
            return new ArenaPlayer(next with { Z = floor }, Heading, FallSpeed: REST, Grounded: true, AirJumpUsed: false, Slamming: false,
                Hero: Hero, TripleJumpUsed: false, Gliding: false, Climbing: null);

        if (terrain.ClimbableWall(next + Vector3.UnitZ * CLIMB_HAND_HEIGHT, inward * CLIMB_REACH) is {} wall)
            return _Hold(next, wall, Hero);

        var top = climb > ZERO ? next + Vector3.UnitZ * CLIMB_HAND_HEIGHT + inward * CLIMB_REACH : Feet;
        return new ArenaPlayer(top, Heading, FallSpeed: REST, Grounded: false, AirJumpUsed: false, Slamming: false,
            Hero: Hero, TripleJumpUsed: false, Gliding: false, Climbing: null);
    }

    private static ArenaPlayer _Hold(Vector3 feet, ClimbHold wall, LyricHero hero)
    {
        var inward = _Inward(wall);
        return new ArenaPlayer(feet, MathF.Atan2(inward.X, inward.Y), FallSpeed: REST, Grounded: false, AirJumpUsed: false, Slamming: false,
            Hero: hero, TripleJumpUsed: false, Gliding: false, Climbing: wall);
    }

    private static Vector3 _Inward(ClimbHold wall) => Vector3.Normalize(-wall.Normal with { Z = ZERO });
}
