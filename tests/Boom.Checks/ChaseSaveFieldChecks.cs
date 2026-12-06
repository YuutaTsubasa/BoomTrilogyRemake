using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.Engine.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ChaseSaveFieldChecks
{
    [TestMethod]
    public void OlderChaseSavesWithoutLaterFieldsStillLoad()
    {
        var state = ChaseStoryChecks.Stage().Begin().State;
        var save = _Json(state.Write);
        Array.ForEach([nameof(state.Rings), nameof(state.RingCount), nameof(state.Camera), nameof(state.Tip), nameof(state.TipHides), nameof(state.Sequences)],
            name => save.Remove(_Name(name)));
        save[_Name(nameof(state.Rider))]![_Name(nameof(ChaseSegment.Riding.Ride))]!.AsObject().Remove(_Name(nameof(ChaseRide.Boost)));
        var loaded = ChaseStoryState.Read(_Stream(save));
        Assert.IsTrue(loaded.Rings.IsEmpty);
        Assert.AreEqual(ChaseStoryState.STARTING_RINGS, loaded.RingCount);
        Assert.IsNull(loaded.Camera);
        Assert.IsNull(loaded.Tip);
        Assert.IsTrue(loaded.TipHides.IsDefault);
        Assert.IsNull(loaded.Sequences);
        Assert.AreEqual(state.Rider, loaded.Rider);
    }

    [TestMethod]
    public void OlderChaseSegmentsWithoutABoostStillLoad()
    {
        var segment = ChaseStoryChecks.Stage().Begin().State.Rider;
        var save = _Json(segment.Write);
        save[_Name(nameof(ChaseSegment.Riding.Ride))]!.AsObject().Remove(_Name(nameof(ChaseRide.Boost)));
        Assert.AreEqual(segment, ChaseSegment.Read(_Stream(save)));
    }

    [TestMethod]
    public void OlderOpeningStagesWithoutTipsOrSequencesStillLoad()
    {
        var stage = ChaseStoryChecks.Stage();
        var save = _Json(stage.Write);
        Assert.IsTrue(save.Remove(_Name(nameof(stage.Tips))));
        Assert.IsTrue(save.Remove(_Name(nameof(stage.Sequences))));
        var loaded = OpeningStage.Read(_Stream(save));
        Assert.IsTrue(loaded.Tips.IsEmpty);
        Assert.IsTrue(loaded.Sequences.IsEmpty);
    }

    [TestMethod]
    public void AnExplicitlyNullRingHistoryIsRejected()
    {
        var save = _Json(ChaseStoryChecks.Stage().Begin().State.Write);
        save[_Name(nameof(ChaseStoryState.Rings))] = null;
        Assert.ThrowsExactly<InvalidDataException>(() => ChaseStoryState.Read(_Stream(save)));
    }

    [TestMethod]
    public void ExplicitlyNullTipsOrSequencesAreRejected() =>
        Array.ForEach([nameof(OpeningStage.Tips), nameof(OpeningStage.Sequences)], name =>
        {
            var save = _Json(ChaseStoryChecks.Stage().Write);
            save[_Name(name)] = null;
            Assert.ThrowsExactly<JsonException>(() => OpeningStage.Read(_Stream(save)));
        });

    private static JsonObject _Json(Action<Stream> write)
    {
        using var file = new MemoryStream();
        write(file);
        return JsonNode.Parse(file.ToArray())!.AsObject();
    }

    private static MemoryStream _Stream(JsonObject save) => new(Encoding.UTF8.GetBytes(save.ToJsonString()), false);

    private static string _Name(string property) => JsonNamingPolicy.CamelCase.ConvertName(property);
}
