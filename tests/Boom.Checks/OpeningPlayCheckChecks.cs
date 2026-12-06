using System.Numerics;
using System.Text.Json.Nodes;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class OpeningPlayCheckChecks
{
    private const string MIDDLE = "middle", LAST = "last", ARENA_MUSIC = "battle", FILMS = "films", RESUME = "resume";
    private const int FIRST = 0, SECOND = 1, NEXT = 1;
    private const float BEAM_AT = 3, WIDE = 2, NARROW = .25f;

    [TestMethod]
    public void TheVerifierAcceptsOldAndNewCooksWithTheirOwnTotals()
    {
        var stage = ChaseStoryChecks.Stage();
        var gate = stage.Films[FIRST].Trigger;
        var wide = new ChaseTrigger(gate.Position, gate.AxisX, gate.AxisY, gate.AxisZ, -new Vector3(WIDE, NARROW, WIDE), new Vector3(WIDE, NARROW, WIDE));
        var beam = new ChaseFilmCue(MIDDLE, null, wide, NEXT, resume: Vector3.UnitY * BEAM_AT);
        var beamed = stage with { Films = [beam, stage.Films[SECOND]] };
        var cooked = OpeningPlayCheck.Chase(beamed);
        Assert.AreEqual(OpeningPhase.Arena, cooked.Phase);
        Assert.AreEqual(OpeningPhase.Arena, OpeningPlayCheck.Chase(beamed, cooked).Phase);

        var older = _Without(beamed, RESUME);
        Assert.IsNull(older.Films[FIRST].Resume);
        var old = OpeningPlayCheck.Chase(older);
        Assert.AreEqual(OpeningPhase.Arena, old.Phase);
        Assert.AreNotEqual(cooked.Chase.State.Tick, old.Chase.State.Tick);
    }

    [TestMethod]
    public void TheArenaStartsWithTheStartingRingsPlusTheCollectedOnes()
    {
        var run = OpeningPlayCheck.Chase(ChaseStoryChecks.Stage());
        Assert.AreEqual(OpeningPhase.Arena, run.Phase);
        Assert.AreEqual(ChaseStoryState.STARTING_RINGS + run.Chase.State.Rings.Count, run.Arena!.Fight.Rings);
    }

    [TestMethod]
    public void TheVerifierRejectsAChaseThatNeverArrivesOrDiffersBetweenRuns()
    {
        var stage = ChaseStoryChecks.Stage();
        var stranded = stage with { Films = [stage.Films[FIRST], new ChaseFilmCue(LAST, ARENA_MUSIC, stage.Films[SECOND].Trigger, FIRST)] };
        Assert.ThrowsExactly<InvalidDataException>(() => OpeningPlayCheck.Chase(stranded));
        Assert.ThrowsExactly<InvalidDataException>(() => OpeningPlayCheck.Chase(stage, new OpeningRun(stage)));
    }

    private static OpeningStage _Without(OpeningStage stage, string field)
    {
        using var file = new MemoryStream();
        stage.Write(file);
        var json = JsonNode.Parse(file.ToArray())!;
        Array.ForEach(json[FILMS]!.AsArray().ToArray(), film => film!.AsObject().Remove(field));
        using var older = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json.ToJsonString()));
        return OpeningStage.Read(older);
    }
}
