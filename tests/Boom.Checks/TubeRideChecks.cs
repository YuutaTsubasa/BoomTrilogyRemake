using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class TubeRideChecks
{
    private sealed class Floor : IArenaPlayerTerrain
    {
        public Vector3 Slide(Vector3 start, Vector3 destination) => destination;
        public Vector3 Slide(Vector3 start, Vector3 destination, float bodyHeight) => destination;
        public float? Height(Vector3 feet, float minimum, float maximum) => minimum <= GROUND && maximum >= GROUND ? GROUND : null;
        public float? Ceiling(Vector3 feet, float minimum, float maximum) => null;
        public Vector2 ChaseGoal(ArenaEnemyId enemy, Vector2 player) => player;
    }

    private const string HERO = "Sonic", KIND = "BrbCommando|Swordsman", WIN = "win", MUSIC = "discovery", NAME = "tube";
    private const string STUCK = "The hero never reached the expected state.";
    private const int ONE = 1, TWO = 2, NONE = 0, LIMIT = 600;
    private const float GROUND = 0f, FULL = 1f, ENTRY = 5f, UP = 10f, END = 20f, RISING = .2f, FALLING = -1f, HALF = 2f, DEPTH = 2f, HIGH = 2f;
    private static readonly ArenaInput RUN = new ArenaInput(FULL, GROUND, GROUND,
        Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false);
    private static readonly ChaseTrigger BOX = new(Vector3.UnitY * ENTRY, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ,
        new(-FULL, -DEPTH, GROUND), new(FULL, DEPTH, HIGH));

    [TestMethod]
    public void JumpEntriesOnlyTakeARisingHero()
    {
        var walk = _Tube(false);
        var jump = _Tube(true);
        var inside = Vector3.UnitY * ENTRY;
        Assert.IsTrue(walk.Boards(inside, GROUND));
        Assert.IsFalse(walk.Boards(Vector3.UnitY * END, GROUND));
        Assert.IsFalse(jump.Boards(inside, FALLING));
        Assert.IsFalse(jump.Boards(inside, GROUND));
        Assert.IsTrue(jump.Boards(inside, RISING));
    }

    [TestMethod]
    public void TheTubeCarriesTheHeroAlongItsPathAndReleasesItAtTheEnd()
    {
        var tube = _Tube(false);
        var fighter = new ArenaSpawn(new(ONE, ONE, NONE), KIND, new(END * END, END * END, GROUND), GROUND, NONE, ONE, NONE);
        var plan = new ArenaBattlePlan(new([fighter]), new([fighter with { Id = new(TWO, TWO, NONE), ActivationTick = NONE }]), ONE, WIN, MUSIC);
        var session = new ArenaSession(new(HERO, Vector3.Zero, GROUND, ONE), NONE, plan, tubes: [tube]);
        var floor = new Floor();
        session.Step(RUN with { NextHero = true }, floor);
        Assert.AreEqual(LyricHero.Tails, session.Player.Hero);

        _Run(session, floor, () => session.Riding != null);
        var boarded = session.Player.Feet;
        _Run(session, floor, () => session.Riding == null);

        Assert.IsGreaterThanOrEqualTo(ENTRY - DEPTH, boarded.Y);
        Assert.AreEqual(tube.Path[^ONE], session.Player.Feet);
        Assert.AreEqual(GROUND, session.Player.Heading, HALF);
        Assert.IsFalse(session.Player.Grounded);
        Assert.AreEqual(LyricHero.Tails, session.Player.Hero);
    }

    [TestMethod]
    public void AfterTheFightIsClearedRidingATubeLeavesTheFightStopped()
    {
        const int BATTLE = 600;
        var fighter = new ArenaSpawn(new(ONE, ONE, NONE), KIND, Vector3.Zero, GROUND, NONE, ONE, NONE);
        var plan = new ArenaBattlePlan(new([fighter]), new([fighter with { Id = new(TWO, ONE, NONE), ActivationTick = NONE }]), ONE, WIN, MUSIC);
        var session = new ArenaSession(new(HERO, Vector3.Zero, GROUND, ONE), NONE, plan, tubes: [_Tube(false)]);
        var floor = new Floor();
        var strike = new ArenaInput(GROUND, GROUND, GROUND, Jump: false, Slam: false, Attack: true, HoldJump: false, NextHero: false);
        Assert.IsTrue(Enumerable.Range(ONE, BATTLE).Any(_ =>
        {
            session.Step(strike, floor);
            return session.Fight.Movie != null;
        }));
        session.Fight.FinishMovie(WIN);
        var tick = session.Fight.Tick;

        _Run(session, floor, () => session.Riding != null);
        _Run(session, floor, () => session.Riding == null);

        Assert.AreEqual(MUSIC, session.Fight.Music);
        Assert.AreEqual(tick, session.Fight.Tick);
        Assert.AreEqual(_Tube(false).Path[^ONE], session.Player.Feet);
    }

    [TestMethod]
    public void ACombatRespawnWhileRidingEndsTheRideAtTheCheckpoint()
    {
        const float CRAWL = .5f, LONG = 200f, AHEAD = 8f;
        var tube = new TubeRide(NAME, [new(Vector3.Zero, GROUND, BOX)], [Vector3.UnitY * ENTRY, Vector3.UnitY * LONG], CRAWL, false);
        var fighter = new ArenaSpawn(new(ONE, ONE, NONE), KIND, Vector3.UnitY * (ENTRY + AHEAD), GROUND, NONE, ONE, NONE);
        var plan = new ArenaBattlePlan(new([fighter]), new([fighter with { Id = new(TWO, ONE, NONE), ActivationTick = NONE }]), ONE, WIN, MUSIC);
        var session = new ArenaSession(new(HERO, Vector3.Zero, GROUND, ONE), NONE, plan, tubes: [tube]);
        var floor = new Floor();

        _Run(session, floor, () => session.Riding != null);
        var hit = _Until(session, floor);

        Assert.IsTrue(hit.Respawn);
        Assert.IsNull(session.Riding);
        Assert.AreEqual(session.Checkpoint, session.Player.Feet);
        session.Step(default, floor);
        Assert.IsNull(session.Riding);
    }

    [TestMethod]
    public void RepeatedPathPointsDoNotBreakTheHeading()
    {
        var end = new Vector3(GROUND, END, UP);
        var tube = new TubeRide(NAME, [new(Vector3.Zero, GROUND, BOX)], [new(GROUND, ENTRY, UP), end, end], TubeRide.DEFAULT_SPEED, false);

        Assert.AreEqual(END - ENTRY, tube.Length);
        Assert.AreEqual(GROUND, tube.Heading(tube.Length));
        Assert.AreEqual(end, tube.At(tube.Length));
    }

    private static ArenaFightFrame _Until(ArenaSession session, IArenaPlayerTerrain terrain, int left = LIMIT)
    {
        Assert.IsGreaterThan(NONE, left, STUCK);
        Assert.IsNotNull(session.Riding, STUCK);
        var frame = session.Step(default, terrain);
        return frame.Respawn ? frame : _Until(session, terrain, left - ONE);
    }

    private static TubeRide _Tube(bool jump) => new(NAME, [new(Vector3.Zero, GROUND, BOX)],
        [Vector3.UnitY * ENTRY, new(GROUND, ENTRY, UP), new(GROUND, END, UP)], TubeRide.DEFAULT_SPEED, jump);

    private static void _Run(ArenaSession session, IArenaPlayerTerrain terrain, Func<bool> done, int left = LIMIT)
    {
        Assert.IsGreaterThan(NONE, left, STUCK);
        session.Step(RUN, terrain);
        if (done())
            return;

        _Run(session, terrain, done, left - ONE);
    }
}
