using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldMovieCaptionChecks
{
    private const string TIME = "Time", DURATION = "Duration", STRING = "String", SPEAKER = "Speaker", SUBTITLE = "Subtitle";
    private const string KEY = "hello", MISSING = "absent", FIRST = "First", SECOND = "Second", EXPECTED = "世界";
    private const uint ROOT = 0;
    private const float EARLY = 2.7f, LATE = 3.2f, LENGTH = 1.1f;
    private static readonly HandheldStringTable STRINGS = HandheldStringTable.Read(Convert.FromHexString(HandheldStringTableChecks.FIXTURE));

    [TestMethod]
    public void ChoosesTheNewerSubtitleWhenTwoSpeakerIntervalsOverlap()
    {
        const int BEFORE = 2699, START = 2700, OVERLAP = 3200, END = 4300;
        var root = new HandheldScriptNode(ROOT, [], [_Cue(LATE, LENGTH, KEY, SECOND), _Cue(EARLY, LENGTH, KEY, FIRST)]);
        var cues = HandheldMovieCaptions.Read([root], STRINGS);
        MovieCaption? At(int ms) => HandheldMovieCaptions.At(cues, TimeSpan.FromMilliseconds(ms));
        Assert.IsNull(At(BEFORE));
        Assert.AreEqual(EXPECTED, At(START)?.Text);
        Assert.AreEqual(FIRST, At(START)?.Speaker);
        Assert.AreEqual(SECOND, At(OVERLAP)?.Speaker);
        Assert.IsNull(At(END));
    }

    [TestMethod]
    [DataRow(-1f, LENGTH, KEY)]
    [DataRow(float.NaN, LENGTH, KEY)]
    [DataRow(EARLY, 0f, KEY)]
    [DataRow(EARLY, float.PositiveInfinity, KEY)]
    [DataRow(EARLY, LENGTH, MISSING)]
    public void RejectsInvalidTimingAndMissingDialogue(float time, float duration, string key)
    {
        var root = new HandheldScriptNode(ROOT, [], [_Cue(time, duration, key, FIRST)]);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldMovieCaptions.Read([root], STRINGS));
    }

    private static HandheldScriptNode _Cue(float start, float duration, string key, string speaker) => new(HandheldNameHash.Compute(SUBTITLE),
        [_Number(TIME, start), _Number(DURATION, duration), _Text(STRING, key), _Text(SPEAKER, speaker)], []);

    private static HandheldScriptAttribute _Number(string name, float value) => new(HandheldNameHash.Compute(name), [..BitConverter.GetBytes(value)], null);
    private static HandheldScriptAttribute _Text(string name, string value) => new(HandheldNameHash.Compute(name), [], value);
}
