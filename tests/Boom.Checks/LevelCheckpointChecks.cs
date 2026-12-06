using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LevelCheckpointChecks
{
    private sealed class Ledge(float edge) : IArenaPlayerTerrain
    {
        public Vector3 Slide(Vector3 start, Vector3 destination) => destination;
        public Vector3 Slide(Vector3 start, Vector3 destination, float bodyHeight) => destination;
        public float? Height(Vector3 feet, float minimum, float maximum) => feet.Y < edge && minimum <= FLOOR && maximum >= FLOOR ? FLOOR : null;
        public float? Ceiling(Vector3 feet, float minimum, float maximum) => null;
        public Vector2 ChaseGoal(ArenaEnemyId enemy, Vector2 player) => player;
    }

    private const string HERO = "Sonic", KIND = "BrbCommando|Swordsman", FIRST_NAME = "first", BACK_NAME = "back", WIN = "win", MUSIC = "discovery";
    private const string STUCK = "The hero never reached the expected state.";
    private const int ONE = 1, TWO = 2, LATER = 20, EARLIER = 10, NO_RINGS = 0, LIMIT = 600;
    private const float FLOOR = 0f, FULL = 1f, NEAR = 5f, BACK = 9f, EDGE = 12f, FAR = 100f, RADIUS = 2f, TURNED = 1f, HALF = .5f;
    private static readonly ArenaInput RUN = new ArenaInput(FULL, FLOOR, FLOOR,
        Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false);

    [TestMethod]
    public void SphereAndBoxVolumesFollowTheirShapes()
    {
        var sphere = new CheckpointVolume(Vector3.UnitY * NEAR, RADIUS);
        var box = new CheckpointVolume(Vector3.Zero, FLOOR, new(Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, -Vector3.One, Vector3.One));
        Assert.IsTrue(sphere.Contains(Vector3.UnitY * (NEAR + RADIUS * HALF)));
        Assert.IsFalse(sphere.Contains(Vector3.UnitY * (NEAR + RADIUS + HALF)));
        Assert.IsTrue(box.Contains(Vector3.One * HALF));
        Assert.IsFalse(box.Contains(Vector3.UnitX * RADIUS));
    }

    [TestMethod]
    public void HigherCheckpointsMoveTheRespawnAndFallsReturnThere()
    {
        var later = _Checkpoint(FIRST_NAME, LATER, NEAR);
        var earlier = _Checkpoint(BACK_NAME, EARLIER, BACK);
        var fighter = new ArenaSpawn(new(ONE, ONE, NO_RINGS), KIND, new(FAR, -FAR, FLOOR), FLOOR, NO_RINGS, ONE, NO_RINGS);
        var plan = new ArenaBattlePlan(new([fighter]), new([fighter with { Id = new(TWO, TWO, NO_RINGS), ActivationTick = NO_RINGS }]), ONE, WIN, MUSIC);
        var session = new ArenaSession(new(HERO, Vector3.Zero, FLOOR, ONE), NO_RINGS, plan, [later, earlier]);
        var terrain = new Ledge(EDGE);

        _Run(session, terrain, () => session.CheckpointNumber == LATER);
        Assert.AreEqual(later.Spawn, session.Checkpoint);
        Assert.AreEqual(TURNED, session.CheckpointHeading);

        _Run(session, terrain, () => session.Player.Feet.Y > BACK);
        Assert.AreEqual(LATER, session.CheckpointNumber);

        var fall = _Run(session, terrain, () => session.Player.Feet == later.Spawn);
        Assert.IsTrue(fall.Respawn);
        Assert.AreEqual(TURNED, session.Player.Heading);
        Assert.IsNull(session.Fight.Movie);
    }

    private static LevelCheckpoint _Checkpoint(string name, int number, float distance) =>
        new(name, number, Vector3.UnitY * distance, TURNED, [new(Vector3.UnitY * distance, RADIUS)]);

    private static ArenaFightFrame _Run(ArenaSession session, IArenaPlayerTerrain terrain, Func<bool> done, int left = LIMIT)
    {
        Assert.IsGreaterThan(NO_RINGS, left, STUCK);
        var frame = session.Step(RUN, terrain);
        return done() ? frame : _Run(session, terrain, done, left - ONE);
    }
}
