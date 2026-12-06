using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ArenaClimbChecks
{
    private const int NONE = 0, LIMIT = 600, FULL_STEP = 1;
    private const float GROUND = 0f, WALL = 2f, TOP = 3f, FAR = 10f, WIDE = 10f, FULL = 1f, TOLERANCE = .001f, NEAR = 1.6f;
    private const string STUCK = "The climber never reached the expected state.";
    private static readonly ArenaInput PUSH = new ArenaInput(FULL, GROUND, GROUND,
        Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false), DOWN = new ArenaInput(-FULL, GROUND, GROUND, Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false);

    [TestMethod]
    public void OnlyClimbableWallsAnswerTheReachRay()
    {
        var origin = new Vector3(GROUND, NEAR, ArenaPlayer.CLIMB_HAND_HEIGHT);
        var ray = Vector3.UnitY * ArenaPlayer.CLIMB_REACH;

        var hold = _Terrain(true).ClimbableWall(origin, ray);
        Assert.IsNotNull(hold);
        Assert.AreEqual(WALL, hold.Value.Point.Y, TOLERANCE);
        Assert.AreEqual(-FULL, hold.Value.Normal.Y, TOLERANCE);
        Assert.IsNull(_Terrain(false).ClimbableWall(origin, ray));
        Assert.IsNull(_Terrain(true).ClimbableWall(origin with { Y = GROUND }, ray));

        using var cooked = new MemoryStream();
        _Terrain(true).Write(cooked);
        cooked.Position = NONE;
        Assert.IsNotNull(ArenaTerrain.Read(cooked).ClimbableWall(origin, ray));
    }

    [TestMethod]
    public void KnucklesClimbsAtTheAnimationSpeedAndPullsHimselfOverTheTop()
    {
        var terrain = _Terrain(true);
        var knuckles = new ArenaPlayer(Vector3.Zero, GROUND, FallSpeed: ArenaPlayer.REST, Grounded: true, AirJumpUsed: false, Slamming: false,
            Hero: LyricHero.Knuckles, TripleJumpUsed: false, Gliding: false, Climbing: null);
        var sonic = knuckles with { Hero = LyricHero.Sonic };

        var holding = _Until(knuckles, PUSH, terrain, player => player.Climbing != null);
        var after = holding.Move(PUSH, terrain);
        Assert.AreEqual(ArenaPlayer.CLIMB_UP_SPEED / RoadChase.HERTZ, after.Feet.Z - holding.Feet.Z, TOLERANCE);
        Assert.IsNull(_Until(sonic, PUSH, terrain, player => player.Feet.Y > WALL - FULL).Climbing);

        var top = _Until(after, PUSH, terrain, player => player.Grounded && player.Feet.Z == TOP);
        Assert.IsGreaterThan(WALL, top.Feet.Y);
        Assert.IsNull(top.Climbing);
    }

    [TestMethod]
    public void ClimbingDownLandsAndJumpingLetsGo()
    {
        var terrain = _Terrain(true);
        var holding = _Until(new ArenaPlayer(Vector3.Zero, GROUND, FallSpeed: ArenaPlayer.REST, Grounded: true, AirJumpUsed: false, Slamming: false,
            Hero: LyricHero.Knuckles, TripleJumpUsed: false, Gliding: false, Climbing: null), PUSH, terrain, player => player.Climbing != null);
        var up = Enumerable.Range(NONE, RoadChase.HERTZ / (int)TOP).Aggregate(holding, (player, _) => player.Move(PUSH, terrain));

        var landed = _Until(up, DOWN, terrain, player => player.Grounded);
        var jumped = up.Move(PUSH with { Jump = true }, terrain);

        Assert.AreEqual(GROUND, landed.Feet.Z, TOLERANCE);
        Assert.IsNull(landed.Climbing);
        Assert.IsNull(jumped.Climbing);
        Assert.IsGreaterThan(GROUND, jumped.FallSpeed);
        Assert.AreEqual(LyricHero.Knuckles, jumped.Hero);
    }

    [TestMethod]
    public void SwitchingHeroWhileClimbingLetsGoAsTheNextHero()
    {
        var terrain = _Terrain(true);
        var holding = _Until(new ArenaPlayer(Vector3.Zero, GROUND, FallSpeed: ArenaPlayer.REST, Grounded: true, AirJumpUsed: false, Slamming: false,
            Hero: LyricHero.Knuckles, TripleJumpUsed: false, Gliding: false, Climbing: null), PUSH, terrain, player => player.Climbing != null);

        var switched = holding.Move(PUSH with { NextHero = true }, terrain);
        var after = switched.Move(PUSH, terrain);

        Assert.AreEqual(LyricHero.Amy, switched.Hero);
        Assert.IsNull(switched.Climbing);
        Assert.AreEqual(LyricHero.Amy, after.Hero);
        Assert.IsNull(after.Climbing);
    }

    private static ArenaPlayer _Until(ArenaPlayer player, ArenaInput input, IArenaPlayerTerrain terrain, Func<ArenaPlayer, bool> done, int left = LIMIT)
    {
        Assert.IsGreaterThan(NONE, left, STUCK);
        var next = player.Move(input, terrain);
        return done(next) ? next : _Until(next, input, terrain, done, left - FULL_STEP);
    }

    private static ArenaTerrain _Terrain(bool climbable) => new(
    [
        new(new(-WIDE, -WIDE, GROUND), new(WIDE, -WIDE, GROUND), new(WIDE, WALL, GROUND)),
        new(new(-WIDE, -WIDE, GROUND), new(WIDE, WALL, GROUND), new(-WIDE, WALL, GROUND)),
        new ArenaTriangle(new(-WIDE, WALL, GROUND), new(WIDE, WALL, GROUND), new(WIDE, WALL, TOP)) { Climbable = climbable },
        new ArenaTriangle(new(-WIDE, WALL, GROUND), new(WIDE, WALL, TOP), new(-WIDE, WALL, TOP)) { Climbable = climbable },
        new(new(-WIDE, WALL, TOP), new(WIDE, WALL, TOP), new(WIDE, FAR, TOP)),
        new(new(-WIDE, WALL, TOP), new(WIDE, FAR, TOP), new(-WIDE, FAR, TOP)),
    ], []);
}
