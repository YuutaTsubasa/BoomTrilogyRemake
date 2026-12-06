using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Boom.Remake.Engine.Lyric;
using Boom.Remake.Replays;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ArenaReplayChecks
{
    private const string FILM = "entry", WIN = "win", MUSIC = "discovery", HERO = "Sonic", KIND = "BrbCommando|Swordsman", RING = "ring";
    private const string CONTROLS = """[{"ticks":20,"forward":0,"side":0,"turn":0,"attack":true}]""";
    private const string TICK = "tick", RINGS = "rings", ENEMIES = "enemies", MOVIE = "movie", CUE = "music";
    private const int ZERO = 0, FIRST = 1, SECOND = 2, VICTORY_FRAME = 8;

    [TestMethod]
    public void ArrivedChaseCarriesItsRingsAndInputRunsStopAtVictory()
    {
        using var tape = new MemoryStream(Encoding.UTF8.GetBytes(CONTROLS));
        using var result = new MemoryStream();
        _Run(tape, result, true);
        result.Position = ZERO;
        using var document = JsonDocument.Parse(result);
        var state = document.RootElement;
        Assert.AreEqual(VICTORY_FRAME, state.GetProperty(TICK).GetInt32());
        Assert.AreEqual(ChaseStoryState.STARTING_RINGS + FIRST, state.GetProperty(RINGS).GetInt32());
        Assert.AreEqual(ZERO, state.GetProperty(ENEMIES).GetInt32());
        Assert.AreEqual(WIN, state.GetProperty(MOVIE).GetString());
        Assert.AreEqual(MUSIC, state.GetProperty(CUE).GetString());
    }

    [TestMethod]
    public void ChaseStillOnTheRoadCannotStartTheArena()
    {
        using var tape = new MemoryStream(Encoding.UTF8.GetBytes(CONTROLS));
        using var result = new MemoryStream();
        Assert.ThrowsExactly<InvalidDataException>(() => _Run(tape, result, false));
    }

    private static void _Run(Stream tape, Stream output, bool arrived)
    {
        var start = Vector3.Zero;
        var trigger = new ChaseTrigger(start, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, -Vector3.One, Vector3.One);
        var ending = new ChaseFilmCue(FILM, null, trigger, FIRST, new(HERO, start, ZERO, FIRST));
        var story = new ChaseStoryState(new ChaseSegment.Flying(start, FIRST), FIRST, null, null, [FILM],
            ImmutableSortedDictionary<string, int>.Empty, FILM, FIRST, arrived, [RING], ChaseStoryState.STARTING_RINGS + FIRST,
            Camera: null, Tip: null, TipHides: default, Sequences: null);
        var fighter = new ArenaSpawn(new(FIRST, FIRST, ZERO), KIND, start, ZERO, ZERO, FIRST, ZERO);
        var next = fighter with { Id = new(SECOND, SECOND, ZERO), ActivationTick = ZERO };
        var plan = new ArenaBattlePlan(new([fighter]), new([next]), FIRST, WIN, MUSIC);
        var terrain = new ArenaTerrain([new(-Vector3.One with { Z = ZERO }, Vector3.UnitX * SECOND, Vector3.UnitY * SECOND)], []);
        ArenaReplay.Run(story, ending, plan, terrain, tape, output);
    }
}
