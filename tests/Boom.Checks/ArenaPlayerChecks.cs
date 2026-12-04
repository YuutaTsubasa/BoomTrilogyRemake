using System.Numerics;
using System.Text;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ArenaPlayerChecks
{
    private sealed class Room(float ceiling) : IArenaPlayerTerrain
    {
        public Vector3 Slide(Vector3 start, Vector3 destination) => destination;
        public Vector3 Slide(Vector3 start, Vector3 destination, float bodyHeight) => destination;
        public float? Height(Vector3 feet, float minimum, float maximum) => minimum <= FLOOR && maximum >= FLOOR ? FLOOR : null;
        public float? Ceiling(Vector3 feet, float minimum, float maximum) => minimum <= ceiling && maximum >= ceiling ? ceiling : null;
        public Vector2 ChaseGoal(ArenaEnemyId enemy, Vector2 player) => player;
    }

    private const int FIRST = 1, NEXT = 2, NO_RINGS = 0;
    private const float FLOOR = 0f, FULL = 1f, SPEED = 10f, STEP_ERROR = .1f, LOW_CEILING = 1.55f, HEAD = 1.45f, TOLERANCE = .00001f;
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
        Assert.AreEqual(ArenaPlayer.RUN_SPEED / RoadChase.HERTZ, new Vector2(session.Player.Feet.X, session.Player.Feet.Y).Length(), TOLERANCE);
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
    public void JumpsReachTheOriginalHeightsUnderTheOriginalGravity()
    {
        var jump = new ArenaInput(FLOOR, FLOOR, FLOOR, true);
        var idle = new ArenaInput(FLOOR, FLOOR, FLOOR);
        var first = _Peak(new ArenaPlayer(Vector3.Zero, FLOOR, FLOOR, true).Move(jump, FIELD), idle);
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
}
