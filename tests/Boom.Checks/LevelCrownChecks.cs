using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LevelCrownChecks
{
    private sealed class Floor : IArenaPlayerTerrain
    {
        public Vector3 Slide(Vector3 start, Vector3 destination) => destination;
        public Vector3 Slide(Vector3 start, Vector3 destination, float bodyHeight) => destination;
        public float? Height(Vector3 feet, float minimum, float maximum) => minimum <= GROUND && maximum >= GROUND ? GROUND : null;
        public float? Ceiling(Vector3 feet, float minimum, float maximum) => null;
        public Vector2 ChaseGoal(ArenaEnemyId enemy, Vector2 player) => player;
    }

    private const string HERO = "Sonic", KIND = "BrbCommando|Swordsman", WIN = "win", MUSIC = "discovery", NEAR = "L01_S06_Crown_01", ASIDE = "L01_S07_Crown_01";
    private const int ONE = 1, TWO = 2, NONE = 0, STEPS = 120;
    private const float MEASURED = 1.5f, GROUND = 0f, FULL = 1f, SHORT = .01f, AHEAD = 6f, BESIDE = 3f, FAR = 100f;
    private static readonly ArenaInput RUN = new ArenaInput(FULL, GROUND, GROUND,
        Jump: false, Slam: false, Attack: false, HoldJump: false, NextHero: false);

    [TestMethod]
    public void CrownSpheresOverlapTheHeroPelvisTarget()
    {
        var crown = new LevelCrown(NEAR, Vector3.Zero);
        Assert.IsTrue(crown.Touches(Vector3.UnitX * (MEASURED - SHORT)));
        Assert.IsFalse(crown.Touches(Vector3.UnitX * MEASURED));
    }

    [TestMethod]
    public void RunningPastACrownCollectsItOnceAndLeavesOthers()
    {
        var pelvis = Vector3.UnitZ * LevelCrown.SONIC_BIND_POSE_PELVIS_HEIGHT;
        var fighter = new ArenaSpawn(new(ONE, ONE, NONE), KIND, new(FAR, FAR, GROUND), GROUND, NONE, ONE, NONE);
        var plan = new ArenaBattlePlan(new([fighter]), new([fighter with { Id = new(TWO, TWO, NONE), ActivationTick = NONE }]), ONE, WIN, MUSIC);
        var session = new ArenaSession(new(HERO, Vector3.Zero, GROUND, ONE), NONE, plan, crowns:
            [new(NEAR, Vector3.UnitY * AHEAD + pelvis), new(ASIDE, new Vector3(BESIDE, AHEAD, GROUND) + pelvis)]);

        Enumerable.Range(NONE, STEPS).ToList().ForEach(_ => session.Step(RUN, new Floor()));

        CollectionAssert.AreEquivalent(new[] { NEAR }, session.Crowns.ToArray());
    }
}
