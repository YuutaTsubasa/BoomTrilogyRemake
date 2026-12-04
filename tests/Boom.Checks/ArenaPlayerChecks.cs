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

    private const int FIRST = 1, NEXT = 2, NO_RINGS = 0, NONE = 0;
    private const float FLOOR = 0f, FULL = 1f, SPEED = 10f, LOW_CEILING = 1.55f, HEAD = 1.45f, TOLERANCE = .00001f;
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
            session.Step(new(FULL, FULL, FULL, true, false, true), FIELD);
        });
        Assert.AreEqual(FLOOR, session.Player.Feet.X);
        Assert.AreEqual(FLOOR, session.Player.Feet.Y);
        Assert.IsLessThan(arrival.Position.Z, session.Player.Feet.Z);
        Assert.IsTrue(session.InputEnabled);
        session.Step(new(FULL, FULL, FULL), FIELD);
        Assert.AreEqual(SPEED / RoadChase.HERTZ, new Vector2(session.Player.Feet.X, session.Player.Feet.Y).Length(), TOLERANCE);
        Assert.IsGreaterThan(FLOOR, session.Player.Heading);
    }

    [TestMethod]
    public void CeilingStopsAscentAndLandingRestoresTheAirJump()
    {
        var room = new Room(LOW_CEILING);
        var player = new ArenaPlayer(Vector3.Zero, FLOOR, FLOOR, true);
        var bump = new ArenaPlayer(Vector3.Zero, FLOOR, SPEED).Move(new(FLOOR, FLOOR, FLOOR), room);
        Assert.AreEqual(LOW_CEILING - HEAD, bump.Feet.Z, TOLERANCE);
        Assert.AreEqual(FLOOR, bump.FallSpeed);
        var jumped = player.Move(new(FLOOR, FLOOR, FLOOR, true), FIELD);
        Assert.IsFalse(jumped.Grounded);
        var second = jumped.Move(new(FLOOR, FLOOR, FLOOR, true), FIELD);
        Assert.IsTrue(second.AirJumpUsed);
        var third = second.Move(new(FLOOR, FLOOR, FLOOR, true), FIELD);
        Assert.IsLessThan(second.FallSpeed, third.FallSpeed);
        var landed = third.Move(new(FLOOR, FLOOR, FLOOR, false, true), FIELD);
        landed = landed.Move(new(FLOOR, FLOOR, FLOOR), FIELD);
        Assert.IsTrue(landed.Grounded);
        Assert.IsFalse(landed.Slamming);
        Assert.IsFalse(landed.AirJumpUsed);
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
        var strike = new ArenaInput(FLOOR, FLOOR, FLOOR, Attack: true);
        Assert.IsTrue(Enumerable.Range(FIRST, BATTLE).Any(_ =>
        {
            session.Step(strike, FIELD);
            return session.Fight.Movie != null;
        }));
        session.Fight.FinishMovie(END_MOVIE);
        Assert.AreEqual(EXPLORE, session.Fight.Music);

        var tick = session.Fight.Tick;
        var start = session.Player.Feet;
        var frame = session.Step(new(FULL, FLOOR, FLOOR), FIELD);
        Assert.IsFalse(frame.Respawn);
        Assert.IsEmpty(frame.Events.Spawned);
        Assert.AreEqual(SPEED / RoadChase.HERTZ, Vector3.Distance(start, session.Player.Feet), TOLERANCE);
        Assert.AreEqual(tick, session.Fight.Tick);

        var pit = new Room(float.PositiveInfinity, floor: false);
        var fell = Enumerable.Range(FIRST, PIT).Select(_ => session.Step(new(FLOOR, FLOOR, FLOOR), pit)).Any(step => step.Respawn);
        Assert.IsTrue(fell);
        Assert.AreEqual(session.Checkpoint, session.Player.Feet);
    }
}
