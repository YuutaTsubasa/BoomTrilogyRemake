using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ArenaFightChecks
{
    private sealed class Floor : IArenaTerrain
    {
        public Vector3 Slide(Vector3 start, Vector3 goal) => goal;
        public float? Height(Vector3 feet, float minimum, float maximum) => minimum <= ZERO && maximum >= ZERO ? ZERO : null;
        public Vector2 ChaseGoal(ArenaEnemyId enemy, Vector2 player) => player;
    }

    private const int ZERO = 0, FIRST = 1, SECOND = 2, FULL = 3, ATTACK_TIME = 65, HIT_GRACE = 75, STARTING_RINGS = 18, REMAINING = 8;
    private const string SWORDSMAN = "BrbCommando|Swordsman", MOVIE = "movie", MUSIC = "music";
    private static readonly IArenaTerrain GROUND = new Floor();
    private static readonly Vector3 ORIGIN = Vector3.Zero;

    [TestMethod]
    public void StrikeHitsOnlyTheNearestEnemyAndStompHitsTheWholeRadius()
    {
        var closest = _Spawn(FIRST, FIRST, ORIGIN);
        var distant = _Spawn(FIRST, SECOND, Vector3.UnitX);
        var fight = _Fight(STARTING_RINGS, closest, distant);
        fight.Step(ORIGIN, false, false, GROUND);
        fight.Step(ORIGIN, true, false, GROUND);
        Assert.AreEqual(SECOND, fight.Enemies[closest.Id].Health);
        Assert.AreEqual(FULL, fight.Enemies[distant.Id].Health);
        fight.Step(ORIGIN, false, true, GROUND);
        Assert.IsFalse(fight.Enemies.ContainsKey(closest.Id));
        Assert.AreEqual(FIRST, fight.Enemies[distant.Id].Health);
        var more = fight.Step(ORIGIN, true, false, GROUND);
        Assert.HasCount(FIRST, more.Events.Spawned);
        Assert.HasCount(FIRST, fight.Enemies);
    }

    [TestMethod]
    public void DelayedEnemiesStartCountingDownWhenTheirWaveBecomesActive()
    {
        var first = _Spawn(FIRST, FIRST, ORIGIN);
        var later = _Spawn(FIRST, SECOND, ORIGIN) with { Wave = SECOND, DelayTicks = SECOND };
        var fight = _Fight(STARTING_RINGS, first, later);
        fight.Step(ORIGIN, false, false, GROUND);
        fight.Step(ORIGIN, false, true, GROUND);
        Assert.AreEqual(SECOND, fight.Enemies[later.Id].Delay);
        fight.Step(ORIGIN, false, true, GROUND);
        Assert.IsEmpty(fight.Visible);
        fight.Step(ORIGIN, true, false, GROUND);
        Assert.IsEmpty(fight.Visible);
        fight.Step(ORIGIN, true, false, GROUND);
        Assert.AreEqual(FULL, fight.Visible.Single().Health);
        fight.Step(ORIGIN, true, false, GROUND);
        Assert.AreEqual(SECOND, fight.Enemies[later.Id].Health);
    }

    [TestMethod]
    public void EnemyContactsSharePlayerGraceAndRequestRespawnAtZeroRings()
    {
        var first = _Spawn(FIRST, FIRST, ORIGIN);
        var other = _Spawn(FIRST, SECOND, ORIGIN);
        var fight = _Fight(STARTING_RINGS, first, other);
        var empty = _Fight(ZERO, first, other);
        Array.ForEach(Enumerable.Range(ZERO, ATTACK_TIME).ToArray(), _ =>
        {
            fight.Step(ORIGIN, false, false, GROUND);
            empty.Step(ORIGIN, false, false, GROUND);
        });
        Assert.AreEqual(STARTING_RINGS, fight.Rings);
        Assert.IsFalse(fight.Step(ORIGIN, false, false, GROUND).Respawn);
        Assert.IsTrue(empty.Step(ORIGIN, false, false, GROUND).Respawn);
        Assert.AreEqual(REMAINING, fight.Rings);
        Assert.AreEqual(HIT_GRACE, fight.Grace);
        Array.ForEach(Enumerable.Range(ZERO, ATTACK_TIME).ToArray(), _ => fight.Step(ORIGIN, false, false, GROUND));
        Assert.AreEqual(REMAINING, fight.Rings);
    }

    private static ArenaSpawn _Spawn(int controller, int point, Vector3 position) =>
        new(new(controller, point, ZERO), SWORDSMAN, position, ZERO, ZERO, FIRST, ZERO);

    private static ArenaFight _Fight(int rings, params ArenaSpawn[] initial)
    {
        var next = _Spawn(SECOND, FIRST, ORIGIN) with { ActivationTick = ZERO };
        return new(new(new([..initial]), new([next]), FIRST, MOVIE, MUSIC), rings);
    }
}
