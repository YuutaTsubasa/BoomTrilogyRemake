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
    private const string PAD = "pad", LAST = "last", ARENA_MUSIC = "battle", BOOST_PADS = "boostPads";
    private const int FIRST = 0, SECOND = 1;
    private const float PAD_AT = .5f, BOOST = 60, HOLD = 1, ACCELERATION = 10000, WIDE = 3;

    [TestMethod]
    public void TheVerifierAcceptsStagesCookedWithAndWithoutBoostPads()
    {
        var pad = new ChaseBoostPad(PAD, Vector3.UnitY * PAD_AT, BOOST, HOLD, ACCELERATION);
        var boosted = _Steerable(ChaseStoryChecks.Stage()) with { BoostPads = [pad] };
        var cooked = OpeningPlayCheck.Chase(boosted);
        Assert.AreEqual(OpeningPhase.Arena, cooked.Phase);
        Assert.AreEqual(OpeningPhase.Arena, OpeningPlayCheck.Chase(boosted, cooked).Phase);

        using var file = new MemoryStream();
        boosted.Write(file);
        var json = JsonNode.Parse(file.ToArray())!.AsObject();
        Assert.IsTrue(json.Remove(BOOST_PADS));
        using var older = new MemoryStream(Encoding.UTF8.GetBytes(json.ToJsonString()));
        var stage = OpeningStage.Read(older);
        Assert.IsTrue(stage.BoostPads.IsEmpty);
        var old = OpeningPlayCheck.Chase(stage);
        Assert.AreEqual(OpeningPhase.Arena, old.Phase);
        Assert.IsGreaterThan(cooked.Chase.State.Tick, old.Chase.State.Tick);
    }

    [TestMethod]
    public void TheVerifierRejectsAChaseThatNeverArrivesOrDiffersBetweenRuns()
    {
        var stage = ChaseStoryChecks.Stage();
        var stranded = stage with { Films = [stage.Films[FIRST], new ChaseFilmCue(LAST, ARENA_MUSIC, stage.Films[SECOND].Trigger, FIRST)] };
        Assert.ThrowsExactly<InvalidDataException>(() => OpeningPlayCheck.Chase(stranded));
        Assert.ThrowsExactly<InvalidDataException>(() => OpeningPlayCheck.Chase(stage, new OpeningRun(stage)));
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
