using System.Numerics;
using Boom.Remake.Engine.Lyric;
using Boom.Remake.Player.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class LyricSessionChecks
{
    private const string NEAR = "near", FAR = "far", INTRO = "intro", LAST = "last", MUSIC = "chase", ARENA_MUSIC = "battle";
    private const string FIRST = "road A", SECOND = "road B", HERO = "Sonic", SWORDSMAN = "BrbCommando|Swordsman";
    private const int ZERO = 0, NEXT = 1, CHASE_TICKS = 3, SECOND_RING = 2, ENOUGH = 200, SETTLE = 30, AMY = 3;
    private const float LENGTH = 24, PAD_AT = 4, WIDTH = 2, SPEED = 20, SECONDS = .25f, WINDOW = .25f, FORWARD = 1, CLOSE = 1e-4f, GROUND = 96;

    [TestMethod]
    public void CaptureTicksRejectSignsAndAdvanceStepsWithoutAnArrayOfTicks()
    {
        const string NEGATIVE = "-1", SIGNED = "+3", WORDS = "ten", CAPTURE = "1500";
        const int CAPTURE_TICKS = 1500, MANY = 1000, ARRAY_OF_TICKS = MANY * sizeof(int);
        Assert.IsFalse(LyricCapture.TryTicks(NEGATIVE, out _));
        Assert.IsFalse(LyricCapture.TryTicks(SIGNED, out _));
        Assert.IsFalse(LyricCapture.TryTicks(WORDS, out _));
        Assert.IsTrue(LyricCapture.TryTicks(CAPTURE, out var ticks));
        Assert.AreEqual(CAPTURE_TICKS, ticks);
        const string AMY_NAME = "aMy", NUMBER = "1", UNKNOWN = "Sticks";
        Assert.IsTrue(LyricCapture.TryHero(AMY_NAME, out var hero));
        Assert.AreEqual(LyricHero.Amy, hero);
        Assert.IsFalse(LyricCapture.TryHero(NUMBER, out _));
        Assert.IsFalse(LyricCapture.TryHero(UNKNOWN, out _));

        var session = new LyricSession(_Stage());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => session.Advance(-NEXT));
        session.Advance(ZERO);
        Assert.AreEqual(ZERO, session.Ticks);
        new LyricSession(_Stage()).Advance(MANY);
        _StepEach(new LyricSession(_Stage()), MANY);

        var stepped = new LyricSession(_Stage());
        var advanced = new LyricSession(_Stage());
        var start = GC.GetAllocatedBytesForCurrentThread();
        _StepEach(stepped, MANY);
        var each = GC.GetAllocatedBytesForCurrentThread() - start;
        start = GC.GetAllocatedBytesForCurrentThread();
        advanced.Advance(MANY);
        var whole = GC.GetAllocatedBytesForCurrentThread() - start;
        Assert.AreEqual(stepped.Ticks, advanced.Ticks);
        Assert.AreEqual(stepped.Run.Feet, advanced.Run.Feet);
        Assert.IsLessThan(ARRAY_OF_TICKS, whole - each);
    }

    [TestMethod]
    public void SessionSkipsMoviesFollowsTheRoadAndPicksArenaClips()
    {
        var session = new LyricSession(_Stage());
        Assert.HasCount(SECOND_RING, session.Rings);
        Assert.AreEqual(ChaseStoryState.STARTING_RINGS, session.RingCount);
        Array.ForEach(Enumerable.Range(ZERO, CHASE_TICKS).ToArray(), _ => session.Step(default, default));
        Assert.AreEqual(CHASE_TICKS, session.Ticks);
        Assert.AreEqual(CHASE_TICKS / (float)RoadChase.HERTZ, session.Seconds);
        Assert.AreEqual(OpeningPhase.Chase, session.Run.Phase);
        Assert.AreEqual(LyricSession.CHASE_CLIP, session.Clip);
        Assert.IsTrue(session.Moving);
        Assert.IsLessThan(CLOSE, Vector3.Distance(Vector3.UnitY, session.Forward));
        Assert.IsGreaterThan(session.Run.Feet.Y, session.Camera.Eye.Y);
        CollectionAssert.AreEqual(new[] { new Vector3(GROUND, PAD_AT, ZERO) }, session.Rings.ToArray());
        Assert.AreEqual(ChaseStoryState.STARTING_RINGS + NEXT, session.RingCount);
        Assert.IsEmpty(session.Swordsmen);
        var tails = session.Companion!.Value;
        Assert.AreEqual(ChaseCompanion.GAP, session.Run.Feet.Y - tails.Feet.Y, CLOSE);
        Assert.AreEqual(ChaseCompanion.LANE, tails.Feet.X - session.Run.Feet.X, CLOSE);
        Assert.AreEqual(session.Heading, tails.Heading, CLOSE);

        Assert.IsTrue(Enumerable.Range(ZERO, ENOUGH).Any(_ =>
        {
            session.Step(default, default);
            return session.Run.Phase == OpeningPhase.Arena;
        }));
        Array.ForEach(Enumerable.Range(ZERO, SETTLE).ToArray(), _ => session.Step(default, default));
        Assert.IsFalse(session.Moving);
        Assert.AreEqual(LyricSession.ARENA_IDLE_CLIP, session.Clip);
        Assert.IsNull(session.Companion);
        Assert.AreEqual(session.Run.Arena!.Player.Heading, session.Heading);
        Assert.IsEmpty(session.Rings);
        Assert.AreEqual(session.Run.Arena.Fight.Rings, session.RingCount);
        var enemy = session.Run.Arena.Fight.Visible.Single();
        var drawn = session.Swordsmen.Single();
        Assert.AreEqual(enemy.Position, drawn.Position);
        Assert.AreEqual(enemy.Heading, drawn.Heading);
        CollectionAssert.Contains(new[] { LyricSession.ENEMY_RUN_CLIP, LyricSession.ENEMY_IDLE_CLIP }, drawn.Clip);

        session.Step(default, new ArenaInput(FORWARD, ZERO, ZERO));
        Assert.IsTrue(session.Moving);
        Assert.AreEqual(LyricSession.ARENA_RUN_CLIP, session.Clip);
        var ahead = new Vector3(MathF.Sin(session.Heading), MathF.Cos(session.Heading), ZERO);
        Assert.IsLessThan(ZERO, Vector3.Dot(session.Camera.Eye - session.Run.Feet, ahead));

        Array.ForEach(Enumerable.Range(ZERO, AMY).ToArray(), _ => session.Step(default, new ArenaInput(ZERO, ZERO, ZERO) { NextHero = true }));
        Assert.AreEqual(LyricHero.Amy, session.Hero);
        var jump = new ArenaInput(ZERO, ZERO, ZERO, true);
        session.Step(default, jump);
        Assert.AreEqual(LyricSession.AIR_CLIP, session.Clip);
        Assert.AreEqual(ZERO, session.ClipSeconds);
        session.Step(default, jump);
        Assert.AreEqual(LyricSession.DOUBLE_JUMP_CLIP, session.Clip);
        session.Step(default, default);
        Assert.AreEqual(LyricSession.DOUBLE_JUMP_CLIP, session.Clip);
        Assert.AreEqual(NEXT / (float)RoadChase.HERTZ, session.ClipSeconds);
        session.Step(default, jump);
        Assert.AreEqual(LyricSession.TRIPLE_JUMP_CLIP, session.Clip);
    }

    [TestMethod]
    public void CaptureShowsTheRequestedHeroAtTheRequestedTickOrRefuses()
    {
        var probe = new LyricSession(_Stage());
        Assert.IsTrue(Enumerable.Range(ZERO, ENOUGH).Any(_ =>
        {
            probe.Step(default, default);
            return probe.Run.Phase == OpeningPhase.Arena;
        }));
        var arena = probe.Ticks;
        var late = arena + SETTLE;

        var sonic = LyricCapture.Prepare(_Stage(), late, LyricHero.Sonic);
        var amy = LyricCapture.Prepare(_Stage(), late, LyricHero.Amy);
        Assert.AreEqual(late, sonic.Ticks);
        Assert.AreEqual(late, amy.Ticks);
        Assert.AreEqual(LyricHero.Amy, amy.Hero);
        Assert.AreEqual(sonic.Run.Arena!.Fight.Tick, amy.Run.Arena!.Fight.Tick);
        Assert.AreEqual(sonic.Run.Feet, amy.Run.Feet);

        Assert.ThrowsExactly<InvalidDataException>(() => LyricCapture.Prepare(_Stage(), arena, LyricHero.Tails));
        Assert.ThrowsExactly<InvalidDataException>(() => LyricCapture.Prepare(_Stage(SETTLE), late, LyricHero.Tails));
        Assert.AreEqual(LyricHero.Tails, LyricCapture.Prepare(_Stage(SETTLE), late + NEXT, LyricHero.Tails).Hero);
        Assert.ThrowsExactly<InvalidDataException>(() => LyricCapture.Prepare(_Stage(), CHASE_TICKS, LyricHero.Amy));
        Assert.ThrowsExactly<InvalidDataException>(() => LyricCapture.Prepare(_Stage(), NEXT, LyricHero.Amy));
    }

    private static void _StepEach(LyricSession session, int ticks)
    {
        if (ticks == ZERO)
            return;

        session.Step(default, default);
        _StepEach(session, ticks - NEXT);
    }

    private static OpeningStage _Stage(int lockTicks = ZERO)
    {
        var opening = new ChaseOpening(INTRO, MUSIC, FIRST, Vector3.Zero);
        var pad = new ChaseLaunchPad(Vector3.UnitY * PAD_AT, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ,
            -Vector3.One, Vector3.One, Vector3.UnitY * LENGTH, SPEED, SECONDS);
        var arrival = new ChaseArrival(HERO, Vector3.UnitX * LENGTH, ZERO, NEXT);
        var last = new ChaseFilmCue(LAST, ARENA_MUSIC, Trigger(LENGTH + NEXT), ZERO, arrival);
        var spawn = new ArenaSpawn(new(NEXT, NEXT, ZERO), SWORDSMAN, Vector3.Zero, ZERO, ZERO, NEXT, ZERO);
        var battle = new ArenaBattlePlan(new([spawn]), new([spawn with { Id = new(CHASE_TICKS, CHASE_TICKS, ZERO), Wave = NEXT, ActivationTick = ZERO }]), NEXT, LAST, ARENA_MUSIC, lockTicks);
        var terrain = new ArenaTerrain([new(new(-GROUND, -GROUND, ZERO), new(GROUND, -GROUND, ZERO), Vector3.UnitY * GROUND)], []);
        return new(OpeningStage.SCHEMA, opening, Road(FIRST, ZERO, LENGTH), pad, Road(SECOND, LENGTH, LENGTH + LENGTH), [last],
            new ChaseRings([new(NEAR, Vector3.UnitY), new(FAR, new(GROUND, PAD_AT, ZERO))]), battle, terrain);

        static ChaseTrigger Trigger(float y) => new(Vector3.UnitY * y, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ,
            -Vector3.One * WINDOW, Vector3.One * WINDOW);

        static RoadDefinition Road(string name, float from, float to)
        {
            var a = Vector3.UnitY * from;
            var b = Vector3.UnitY * to;
            return new(name, WIDTH, [new(a, a, a, ZERO), new(b, b, b, ZERO)]);
        }
    }
}
