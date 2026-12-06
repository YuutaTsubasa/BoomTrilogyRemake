using System.Numerics;
using System.Text.Json.Nodes;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseStoryChecks
{
    private const string INTRO = "intro", MIDDLE = "middle", LAST = "last", MUSIC = "chase", ARENA_MUSIC = "battle";
    private const string FIRST = "road A", SECOND = "road B", HERO = "Sonic", SWORDSMAN = "BrbCommando|Swordsman";
    private const int ZERO = 0, NEXT = 1, MIDDLE_TICKS = 3, TO_ARENA = 100;
    private const float LENGTH = 24, PAD_AT = 4, WIDTH = 2, SPEED = 20, SECONDS = .25f, WINDOW = .25f;

    [TestMethod]
    public void TheRingCounterIsStoredSoLossesCanTakeItBelowTheStartingRings()
    {
        var story = _Story();
        Assert.IsTrue(story.FinishMovie(INTRO));
        Array.ForEach(Enumerable.Range(ZERO, MIDDLE_TICKS).ToArray(), _ => story.Step(default));
        var collected = story.State;
        Assert.AreEqual(collected.RingCount, collected.Collect(collected.Rings).RingCount);
        var hit = collected.Lose(ChaseStoryState.STARTING_RINGS);
        Assert.IsTrue(hit.RingCount < ChaseStoryState.STARTING_RINGS);
        Assert.AreEqual(ZERO, hit.Lose(ChaseStoryState.STARTING_RINGS).RingCount);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => hit.Lose(-NEXT));
        using var slot = new MemoryStream();
        hit.Write(slot);
        slot.Position = ZERO;
        Assert.AreEqual(hit.RingCount, _Story(ChaseStoryState.Read(slot)).State.RingCount);
    }

    [TestMethod]
    public void AnOlderSaveWithoutTheCounterStartsFromTheCollectedRings()
    {
        var story = _Story();
        Assert.IsTrue(story.FinishMovie(INTRO));
        Array.ForEach(Enumerable.Range(ZERO, MIDDLE_TICKS).ToArray(), _ => story.Step(default));
        using var slot = new MemoryStream();
        story.State.Write(slot);
        var old = JsonNode.Parse(slot.ToArray())!.AsObject();
        Assert.IsTrue(old.Remove(System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(nameof(ChaseStoryState.RingCount))));
        using var legacy = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(old.ToJsonString()));
        Assert.AreEqual(ChaseStoryState.STARTING_RINGS + story.State.Rings.Count, ChaseStoryState.Read(legacy).RingCount);
    }

    [TestMethod]
    public void PlaybackCompletionResumesMovementAndLoadsTheLeadCharacterInTheArena()
    {
        var story = _Story();
        const int ORIGINAL_START = 20;
        Assert.AreEqual(ORIGINAL_START, story.State.RingCount);
        var waiting = story.State;
        story.Step(default);
        Assert.AreEqual(waiting, story.State);
        Assert.IsFalse(story.FinishMovie(LAST));
        Assert.IsTrue(story.FinishMovie(INTRO));
        Assert.AreEqual(MUSIC, story.State.Music);
        Array.ForEach(Enumerable.Range(ZERO, MIDDLE_TICKS).ToArray(), _ => story.Step(default));
        Assert.AreEqual(MIDDLE, story.State.Movie);
        Assert.IsTrue(story.State.Rings.Contains(FIRST));
        Assert.AreEqual(ORIGINAL_START + story.State.Rings.Count, story.State.RingCount);
        Assert.IsFalse(story.FinishMovie(INTRO));
        using var slot = new MemoryStream();
        story.State.Write(slot);
        slot.Position = ZERO;
        Assert.IsTrue(JsonNode.Parse(slot.ToArray())!.AsObject().ContainsKey(System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(nameof(ChaseStoryState.RingCount))));
        slot.Position = ZERO;
        var loaded = _Story(ChaseStoryState.Read(slot));
        Assert.AreEqual(story.State.RingCount, loaded.State.RingCount);
        Assert.IsTrue(loaded.State.Rings.SetEquals(story.State.Rings));
        Assert.AreEqual(story.Feet, loaded.Feet);
        Assert.IsTrue(loaded.FinishMovie(MIDDLE));
        Array.ForEach(Enumerable.Range(ZERO, TO_ARENA).ToArray(), _ => loaded.Step(default));
        Assert.AreEqual(LAST, loaded.State.Movie);
        var before = loaded.State.Tick;
        loaded.Step(default);
        Assert.AreEqual(before, loaded.State.Tick);
        Assert.IsTrue(loaded.FinishMovie(LAST));
        Assert.AreEqual(ARENA_MUSIC, loaded.State.Music);
        loaded.Step(default);
        Assert.IsTrue(loaded.State.Arrived);
        Assert.AreEqual(HERO, loaded.Arrival?.Hero);
        Assert.AreEqual(Vector3.UnitX * LENGTH, loaded.Feet);
        Assert.AreEqual(before + NEXT, loaded.State.Tick);
        var end = loaded.State;
        loaded.Step(default);
        Assert.AreEqual(end, loaded.State);
    }

    [TestMethod]
    public void AMovieThatBeamsTheHeroesResumesTheChaseFurtherAlongTheRoad()
    {
        const float BEAM_AT = 3;
        var stage = Stage();
        var beamed = new ChaseFilmCue(MIDDLE, null, stage.Films[ZERO].Trigger, NEXT, resume: Vector3.UnitY * BEAM_AT);
        var story = (stage with { Films = [beamed, stage.Films[NEXT]] }).Begin();
        Assert.IsTrue(story.FinishMovie(INTRO));
        Array.ForEach(Enumerable.Range(ZERO, MIDDLE_TICKS).ToArray(), _ => story.Step(default));
        Assert.AreEqual(MIDDLE, story.State.Movie);
        Assert.IsLessThan(BEAM_AT, story.Feet.Y);
        Assert.IsTrue(story.FinishMovie(MIDDLE));
        Assert.AreEqual(BEAM_AT, story.Feet.Y, WINDOW);
        Assert.IsTrue(story.State.Rider is ChaseSegment.Riding { Ride.Road: FIRST });
        story.Step(default);
        Assert.IsGreaterThan(BEAM_AT, story.Feet.Y);
        var far = new ChaseFilmCue(MIDDLE, null, stage.Films[ZERO].Trigger, NEXT, resume: Vector3.UnitX * LENGTH);
        Assert.ThrowsExactly<InvalidDataException>(() => (stage with { Films = [far, stage.Films[NEXT]] }).Begin());
        var arrival = new ChaseArrival(HERO, Vector3.UnitX * LENGTH, ZERO, NEXT);
        Assert.ThrowsExactly<InvalidDataException>(() => new ChaseFilmCue(LAST, null, stage.Films[ZERO].Trigger, ZERO, arrival, Vector3.UnitY));
    }

    [TestMethod]
    public void RingNamesKeepOrdinalOrderAndOlderSavesStartWithAnEmptySet()
    {
        const string UPPER = "Z-ring", LOWER = "a-ring", RINGS = "rings";
        var state = _Story().State;
        using var save = new MemoryStream();
        (state with { Rings = state.Rings.Union([LOWER, UPPER]) }).Write(save);
        save.Position = ZERO;
        var restored = ChaseStoryState.Read(save);
        Assert.AreEqual(UPPER, restored.Rings.First());
        Assert.AreEqual(LOWER, restored.Rings.Last());
        save.Position = ZERO;
        var old = JsonNode.Parse(save)!.AsObject();
        old.Remove(RINGS);
        using var legacy = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(old.ToJsonString()));
        Assert.IsTrue(_Story(ChaseStoryState.Read(legacy)).State.Rings.IsEmpty);
    }

    [TestMethod]
    public void CookedStageKeepsTheChaseInputsRingSetAndArenaConfiguration()
    {
        var stage = Stage();
        using var file = new MemoryStream();
        stage.Write(file);
        file.Position = ZERO;
        var cooked = OpeningStage.Read(file);
        var first = stage.Begin();
        Assert.IsTrue(first.FinishMovie(INTRO));
        first.Step(default);
        var second = cooked.Begin(first.State);
        first.Step(default);
        second.Step(default);
        Assert.AreEqual(first.State.Rider, second.State.Rider);
        Assert.IsTrue(first.State.Rings.SetEquals(second.State.Rings));
        Assert.AreEqual(stage.Battle.Opening.Enemies.Single(), cooked.Battle.Opening.Enemies.Single());
        Assert.AreEqual(stage.Terrain.Faces.Single().A, cooked.Terrain.Faces.Single().A);

        using var unsupported = new MemoryStream();
        (stage with { Version = ZERO }).Write(unsupported);
        unsupported.Position = ZERO;
        Assert.ThrowsExactly<InvalidDataException>(() => OpeningStage.Read(unsupported));
    }

    private static ChaseStory _Story(ChaseStoryState? save = null) => Stage().Begin(save);

    internal static OpeningStage Stage()
    {
        var first = Road(FIRST, ZERO, LENGTH);
        var second = Road(SECOND, LENGTH, LENGTH + LENGTH);
        var opening = new ChaseOpening(INTRO, MUSIC, FIRST, Vector3.Zero);
        var pad = new ChaseLaunchPad(Vector3.UnitY * PAD_AT, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ,
            -Vector3.One, Vector3.One, Vector3.UnitY * LENGTH, SPEED, SECONDS);
        var middle = new ChaseFilmCue(MIDDLE, null, Trigger(NEXT), NEXT);
        var arrival = new ChaseArrival(HERO, Vector3.UnitX * LENGTH, ZERO, NEXT);
        var last = new ChaseFilmCue(LAST, ARENA_MUSIC, Trigger(LENGTH + NEXT), ZERO, arrival);
        var rings = new ChaseRings([new(FIRST, Vector3.UnitY), new(SECOND, Vector3.UnitY * LENGTH)]);
        var spawn = new ArenaSpawn(new(NEXT, NEXT, ZERO), SWORDSMAN, Vector3.Zero, ZERO, ZERO, NEXT, ZERO);
        var next = spawn with { Id = new(MIDDLE_TICKS, MIDDLE_TICKS, ZERO), Wave = NEXT, ActivationTick = ZERO };
        var battle = new ArenaBattlePlan(new([spawn]), new([next]), NEXT, LAST, ARENA_MUSIC);
        var terrain = new ArenaTerrain([new(Vector3.Zero, Vector3.UnitX, Vector3.UnitY)], []);
        return new(OpeningStage.SCHEMA, opening, first, pad, second, [middle, last], rings, battle, terrain, Tips: [], Sequences: []);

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
