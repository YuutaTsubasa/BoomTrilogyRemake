using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Boom.Remake.Assets.Lyric;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class OpeningPlayCheckChecks
{
    private const string PAD = "pad", MIDDLE = "middle", LAST = "last", ARENA_MUSIC = "battle";
    private const string FILMS = "films", RESUME = "resume", BOOST_PADS = "boostPads";
    private const int FIRST = 0, SECOND = 1, NEXT = 1;
    private const float PAD_AT = .5f, BOOST = 60, HOLD = 1, ACCELERATION = 10000, WIDE = 3, BEAM_AT = 3, GATE = 2, NARROW = .25f;

    [TestMethod]
    public void TheVerifierAcceptsStagesCookedWithAndWithoutTheBeam()
    {
        var stage = _Steerable(ChaseStoryChecks.Stage());
        var gate = stage.Films[FIRST].Trigger;
        var wide = new ChaseTrigger(gate.Position, gate.AxisX, gate.AxisY, gate.AxisZ, -new Vector3(GATE, NARROW, GATE), new Vector3(GATE, NARROW, GATE));
        var beam = new ChaseFilmCue(MIDDLE, null, wide, NEXT, resume: Vector3.UnitY * BEAM_AT);
        var beamed = stage with { Films = [beam, stage.Films[SECOND]] };
        var cooked = OpeningPlayCheck.Chase(beamed);
        Assert.AreEqual(OpeningPhase.Arena, cooked.Phase);
        Assert.AreEqual(OpeningPhase.Arena, OpeningPlayCheck.Chase(beamed, cooked).Phase);

        var older = _Without(beamed, json => Array.ForEach(json[FILMS]!.AsArray().ToArray(), film => film!.AsObject().Remove(RESUME)));
        Assert.IsNull(older.Films[FIRST].Resume);
        var old = OpeningPlayCheck.Chase(older);
        Assert.AreEqual(OpeningPhase.Arena, old.Phase);
        Assert.AreNotEqual(cooked.Chase.State.Tick, old.Chase.State.Tick);
    }

    [TestMethod]
    public void TheVerifierAcceptsStagesCookedWithAndWithoutBoostPads()
    {
        var pad = new ChaseBoostPad(PAD, Vector3.UnitY * PAD_AT, BOOST, HOLD, ACCELERATION);
        var boosted = _Steerable(ChaseStoryChecks.Stage()) with { BoostPads = [pad] };
        var cooked = OpeningPlayCheck.Chase(boosted);
        Assert.AreEqual(OpeningPhase.Arena, cooked.Phase);
        Assert.AreEqual(OpeningPhase.Arena, OpeningPlayCheck.Chase(boosted, cooked).Phase);

        var stage = _Without(boosted, json => Assert.IsTrue(json.AsObject().Remove(BOOST_PADS)));
        Assert.IsTrue(stage.BoostPads.IsEmpty);
        var old = OpeningPlayCheck.Chase(stage);
        Assert.AreEqual(OpeningPhase.Arena, old.Phase);
        Assert.IsGreaterThan(cooked.Chase.State.Tick, old.Chase.State.Tick);
    }

    [TestMethod]
    public void TheArenaStartsWithTheStartingRingsPlusTheCollectedOnes()
    {
        var run = OpeningPlayCheck.Chase(_Steerable(ChaseStoryChecks.Stage()));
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

    private static OpeningStage _Without(OpeningStage stage, Action<JsonNode> remove)
    {
        using var file = new MemoryStream();
        stage.Write(file);
        var json = JsonNode.Parse(file.ToArray())!;
        remove(json);
        using var older = new MemoryStream(Encoding.UTF8.GetBytes(json.ToJsonString()));
        return OpeningStage.Read(older);
    }

    private static OpeningStage _Steerable(OpeningStage stage)
    {
        var pad = stage.LaunchPad;
        var reach = new Vector3(WIDE, pad.Max.Y, pad.Max.Z);
        return stage with
        {
            LaunchPad = new(pad.Position, pad.AxisX, pad.AxisY, pad.AxisZ, -reach, reach, pad.Target, pad.Speed, pad.Duration),
        };
    }
}
