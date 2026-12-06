using System.Numerics;
using System.Text;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ArenaPlayerChecks
{
    private sealed class Room(float ceiling, bool floor = true) : IArenaPlayerTerrain
    {
        public Vector3 Slide(Vector3 start, Vector3 destination) => destination;
        public Vector3 Slide(Vector3 start, Vector3 destination, float bodyHeight) => destination;
        public float? Height(Vector3 feet, float minimum, float maximum) => floor && minimum <= FLOOR && maximum >= FLOOR ? FLOOR : null;
        public float? Ceiling(Vector3 feet, float minimum, float maximum) => minimum <= ceiling && maximum >= ceiling ? ceiling : null;
        public Vector2 ChaseGoal(ArenaEnemyId enemy, Vector2 player) => player;
    }

    private const int FIRST = 1, NEXT = 2, NO_RINGS = 0, NONE = 0, LANDING = 240, GLIDE = 40;
    private const float STEP = 1f / RoadChase.HERTZ, FLOOR = 0f, FULL = 1f, SPEED = 10f, STEP_ERROR = .1f, LOW_CEILING = 1.55f, HEAD = 1.45f, TOLERANCE = .00001f;
    private const string MOVIE = "last film", SONIC = "Sonic", NODES = "</Nodes>", EDGES = "</Edges>";
    private const string CONTROL_NODE = """<Node Id="14" Class="BRB:CharacterSetInput"/></Nodes>""";
    private const string CONTROL_WIRING = """
        <Edge enabled="1" nodeOut="1" portOut="out" nodeIn="14" portIn="Disable"/>
        <Edge enabled="1" nodeOut="4" portOut="out" nodeIn="14" portIn="Enable"/>
        </Edges>
        """;
    private static readonly IArenaPlayerTerrain FIELD = new Room(float.PositiveInfinity);

    [TestMethod]
    public void CookedLockMasksMovementUntilItsTimerAndPreservesGravity()
    {
        var scene = ArenaBattleChecks.Scene.Replace(NODES, CONTROL_NODE).Replace(EDGES, CONTROL_WIRING);
        using var mission = new MemoryStream(Encoding.UTF8.GetBytes(scene));
        var authored = CryBattleImporter.Read(mission, MOVIE);
        const string KIND = "BrbCommando|Swordsman";
        var plan = new ArenaBattlePlan(new([..authored.Opening.Enemies.Select(enemy => enemy with { Kind = KIND })]),
            new([..authored.Reinforcements.Enemies.Select(enemy => enemy with { Kind = KIND })]), authored.MovieDelay, authored.Movie, authored.Music, authored.InputLockTicks);
        var arrival = new ChaseArrival(SONIC, Vector3.UnitZ, FLOOR, FIRST);
        var session = new ArenaSession(arrival, NO_RINGS, plan);
        Assert.IsGreaterThan(NEXT, plan.InputLockTicks);
        Array.ForEach(Enumerable.Range(FIRST, plan.InputLockTicks).ToArray(), _ =>
        {
            Assert.IsFalse(session.InputEnabled);
            session.Step(new(FULL, FULL, FULL, Jump: true, Slam: false, Attack: true, HoldJump: false, NextHero: false), FIELD);
        });
        Assert.AreEqual(FLOOR, session.Player.Feet.X);
        Assert.AreEqual(FLOOR, session.Player.Feet.Y);
        Assert.IsLessThan(arrival.Position.Z, session.Player.Feet.Z);
        Assert.IsTrue(session.InputEnabled);
        session.Step(new ArenaInput(FULL, FULL, FULL, Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false), FIELD);
        Assert.AreEqual(ArenaPlayer.RUN_SPEED / RoadChase.HERTZ, new Vector2(session.Player.Feet.X, session.Player.Feet.Y).Length(), TOLERANCE);
        Assert.IsGreaterThan(FLOOR, session.Player.Heading);
    }

    [TestMethod]
    public void CeilingStopsAscentAndLandingRestoresTheAirJump()
    {
        var room = new Room(LOW_CEILING);
        var player = new ArenaPlayer(Vector3.Zero, FLOOR, FallSpeed: FLOOR, Grounded: true, AirJumpUsed: false, Slamming: false,
            Hero: LyricHero.Sonic, TripleJumpUsed: false, Gliding: false, Climbing: null);
        var bump = new ArenaPlayer(Vector3.Zero, FLOOR, FallSpeed: SPEED, Grounded: false, AirJumpUsed: false, Slamming: false,
            Hero: LyricHero.Sonic, TripleJumpUsed: false, Gliding: false, Climbing: null).Move(new ArenaInput(FLOOR, FLOOR, FLOOR, Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false), room);
        Assert.AreEqual(LOW_CEILING - HEAD, bump.Feet.Z, TOLERANCE);
        Assert.AreEqual(FLOOR, bump.FallSpeed);
        var jumped = player.Move(new(FLOOR, FLOOR, FLOOR, Jump: true, Slam: false, Attack: false, HoldJump: false, NextHero: false), FIELD);
        Assert.IsFalse(jumped.Grounded);
        var second = jumped.Move(new(FLOOR, FLOOR, FLOOR, Jump: true, Slam: false, Attack: false, HoldJump: false, NextHero: false), FIELD);
        Assert.IsTrue(second.AirJumpUsed);
        var third = second.Move(new(FLOOR, FLOOR, FLOOR, Jump: true, Slam: false, Attack: false, HoldJump: false, NextHero: false), FIELD);
        Assert.IsLessThan(second.FallSpeed, third.FallSpeed);
        var landed = third.Move(new(FLOOR, FLOOR, FLOOR, Jump: false, Slam: true, Attack: false, HoldJump: false, NextHero: false), FIELD);
        landed = landed.Move(new ArenaInput(FLOOR, FLOOR, FLOOR, Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false), FIELD);
        Assert.IsTrue(landed.Grounded);
        Assert.IsFalse(landed.Slamming);
        Assert.IsFalse(landed.AirJumpUsed);
    }

    [TestMethod]
    public void JumpsReachTheOriginalHeightsUnderTheOriginalGravity()
    {
        var jump = new ArenaInput(FLOOR, FLOOR, FLOOR, Jump: true, Slam: false, Attack: false, HoldJump: false, NextHero: false);
        var idle = new ArenaInput(FLOOR, FLOOR, FLOOR, Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false);
        var first = _Peak(new ArenaPlayer(Vector3.Zero, FLOOR, FallSpeed: FLOOR, Grounded: true, AirJumpUsed: false, Slamming: false,
            Hero: LyricHero.Sonic, TripleJumpUsed: false, Gliding: false, Climbing: null).Move(jump, FIELD), idle);
        Assert.AreEqual(ArenaPlayer.JUMP_HEIGHT, first.Feet.Z, STEP_ERROR);
        var second = _Peak(first.Move(jump, FIELD), idle);
        Assert.AreEqual(ArenaPlayer.AIR_JUMP_HEIGHT, second.Feet.Z - first.Feet.Z, STEP_ERROR);
        Assert.AreEqual(MathF.Sqrt(NEXT * ArenaPlayer.GRAVITY * ArenaPlayer.JUMP_HEIGHT), ArenaPlayer.JUMP_SPEED, TOLERANCE);
    }

    private static ArenaPlayer _Peak(ArenaPlayer player, ArenaInput idle)
    {
        var next = player.Move(idle, FIELD);
        return next.Feet.Z <= player.Feet.Z ? player : _Peak(next, idle);
    }

    [TestMethod]
    public void ClearedArenaLetsTheHeroRoamAndStillCatchesFalls()
    {
        const string SWORDSMAN = "BrbCommando|Swordsman", END_MOVIE = "cleared", EXPLORE = "explore";
        const int BATTLE = 600, PIT = 120;
        var opening = new ArenaSpawn(new(FIRST, FIRST, NONE), SWORDSMAN, Vector3.Zero, FLOOR, NONE, FIRST, NONE);
        var reinforcement = new ArenaSpawn(new(NEXT, FIRST, NONE), SWORDSMAN, Vector3.Zero, FLOOR, NONE, NONE, NONE);
        var plan = new ArenaBattlePlan(new([opening]), new([reinforcement]), FIRST, END_MOVIE, EXPLORE);
        var session = new ArenaSession(new ChaseArrival(SONIC, Vector3.Zero, FLOOR, FIRST), NO_RINGS, plan);
        var strike = new ArenaInput(FLOOR, FLOOR, FLOOR, Jump: false, Slam: false, Attack: true, HoldJump: false, NextHero: false);
        Assert.IsTrue(Enumerable.Range(FIRST, BATTLE).Any(_ =>
        {
            session.Step(strike, FIELD);
            return session.Fight.Movie != null;
        }));
        session.Fight.FinishMovie(END_MOVIE);
        Assert.AreEqual(EXPLORE, session.Fight.Music);

        var tick = session.Fight.Tick;
        var start = session.Player.Feet;
        var frame = session.Step(new ArenaInput(FULL, FLOOR, FLOOR,
            Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false), FIELD);
        Assert.IsFalse(frame.Respawn);
        Assert.IsEmpty(frame.Events.Spawned);
        Assert.AreEqual(ArenaPlayer.RUN_SPEED / RoadChase.HERTZ, Vector3.Distance(start, session.Player.Feet), TOLERANCE);
        Assert.AreEqual(tick, session.Fight.Tick);

        var pit = new Room(float.PositiveInfinity, floor: false);
        var fell = Enumerable.Range(FIRST, PIT).Select(_ => session.Step(new ArenaInput(FLOOR, FLOOR, FLOOR,
            Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false), pit)).Any(step => step.Respawn);
        Assert.IsTrue(fell);
        Assert.AreEqual(session.Checkpoint, session.Player.Feet);
    }

    [TestMethod]
    public void NextHeroCyclesThePartyAndKeepsTheirOwnAirMoves()
    {
        var idle = new ArenaInput(FLOOR, FLOOR, FLOOR, Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false);
        var cycle = Enumerable.Range(FIRST, Enum.GetValues<LyricHero>().Length).Aggregate(new[] { new ArenaPlayer(Vector3.Zero, FLOOR, FallSpeed: FLOOR, Grounded: true, AirJumpUsed: false, Slamming: false,
            Hero: LyricHero.Sonic, TripleJumpUsed: false, Gliding: false, Climbing: null) },
            (seen, _) => [..seen, seen[^FIRST].Move(idle with { NextHero = true }, FIELD)]);
        CollectionAssert.AreEqual(new[] { LyricHero.Sonic, LyricHero.Tails, LyricHero.Knuckles, LyricHero.Amy, LyricHero.Sonic },
            cycle.Select(player => player.Hero).ToArray());

        Assert.AreEqual(NEXT, _Jumps(LyricHero.Sonic));
        Assert.AreEqual(NEXT, _Jumps(LyricHero.Knuckles));
        Assert.AreEqual(NEXT + FIRST, _Jumps(LyricHero.Amy));

        var tails = new ArenaPlayer(Vector3.Zero, FLOOR, FallSpeed: FLOOR, Grounded: true, AirJumpUsed: false, Slamming: false,
            Hero: LyricHero.Tails, TripleJumpUsed: false, Gliding: false, Climbing: null).Move(idle with { Jump = true }, FIELD);
        var hold = idle with { HoldJump = true };
        var gliding = Enumerable.Range(FIRST, GLIDE).Aggregate(tails, (player, _) => player.Move(hold, FIELD));
        Assert.IsTrue(gliding.Gliding);
        Assert.AreEqual(ArenaPlayer.GLIDE_DESCENT, gliding.FallSpeed);
        var held = gliding.Move(hold, FIELD);
        Assert.AreEqual(ArenaPlayer.GLIDE_DESCENT * STEP, held.Feet.Z - gliding.Feet.Z, TOLERANCE);
        var released = held.Move(idle, FIELD);
        Assert.IsFalse(released.Gliding);
        Assert.IsLessThan(ArenaPlayer.GLIDE_DESCENT, released.FallSpeed);
        var sonic = Enumerable.Range(FIRST, GLIDE).Aggregate(new ArenaPlayer(Vector3.Zero, FLOOR, FallSpeed: FLOOR, Grounded: true, AirJumpUsed: false, Slamming: false,
            Hero: LyricHero.Sonic, TripleJumpUsed: false, Gliding: false, Climbing: null).Move(idle with { Jump = true }, FIELD),
            (player, _) => player.Move(hold, FIELD));
        Assert.IsFalse(sonic.Gliding);
        Assert.IsLessThan(ArenaPlayer.GLIDE_DESCENT, sonic.FallSpeed);

        var spent = Enumerable.Range(FIRST, GLIDE).Aggregate(held, (player, _) => player.Move(hold, FIELD));
        var landed = Enumerable.Range(FIRST, LANDING).Aggregate(spent, (player, _) => player.Move(idle, FIELD));
        Assert.IsTrue(landed.Grounded);
        Assert.IsFalse(landed.Gliding);
        Assert.IsFalse(landed.TripleJumpUsed);
        Assert.AreEqual(LyricHero.Tails, landed.Hero);
    }

    private static ArenaPlayer _Fall(ArenaPlayer player, ArenaInput idle) =>
        player.FallSpeed < FLOOR ? player : _Fall(player.Move(idle, FIELD), idle);

    private static int _Jumps(LyricHero hero)
    {
        var start = new ArenaPlayer(Vector3.Zero, FLOOR, FallSpeed: FLOOR, Grounded: true, AirJumpUsed: false, Slamming: false,
            Hero: hero, TripleJumpUsed: false, Gliding: false, Climbing: null);
        return _Airtime(start.Move(new(FLOOR, FLOOR, FLOOR, Jump: true, Slam: false, Attack: false, HoldJump: false, NextHero: false), FIELD), FIRST);
    }

    private static int _Airtime(ArenaPlayer player, int jumps)
    {
        if (player.Grounded)
            return jumps;

        var next = player.Move(new(FLOOR, FLOOR, FLOOR, Jump: player.FallSpeed < FLOOR, Slam: false, Attack: false, HoldJump: false, NextHero: false), FIELD);
        return _Airtime(next, jumps + (!next.Grounded && next.FallSpeed > player.FallSpeed ? FIRST : NONE));
    }
}
