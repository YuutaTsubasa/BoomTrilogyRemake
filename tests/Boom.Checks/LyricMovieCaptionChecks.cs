using Boom.Remake.Assets.WiiU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LyricMovieCaptionChecks
{
    private const string STRINGS = "00000001000000020000000100000000f0000001000000006e2c8a660000", FRAMES = "00000001000000030000000200000002000000010000001800000030f0000001";
    private const string HEADER = "4b423269000000006000000000000000000000000000000000000000c05d0000e9030000", LINE = "測試";
    private const int START_MS = 1001, END_MS = 2002, LAST = 1, RATE = 28, WORD = sizeof(uint);

    [TestMethod]
    public void JoinsBigEndianStringIdsAndUsesTheMoviesRationalFrameRate()
    {
        var cues = LyricMovieCaptions.Read(Convert.FromHexString(STRINGS), Convert.FromHexString(FRAMES), Convert.FromHexString(HEADER));
        var cue = cues.Single();
        Assert.AreEqual(START_MS, cue.StartMilliseconds);
        Assert.AreEqual(END_MS, cue.EndMilliseconds);
        Assert.AreEqual(LINE, cue.Text);
        Assert.AreEqual(string.Empty, cue.Speaker);
    }

    [TestMethod]
    public void RejectsBrokenTextHashesTruncatedRowsAndZeroMovieRate()
    {
        var strings = Convert.FromHexString(STRINGS);
        var frames = Convert.FromHexString(FRAMES);
        var header = Convert.FromHexString(HEADER);
        Assert.ThrowsExactly<InvalidDataException>(() => LyricMovieCaptions.Read(strings[..^LAST], frames, header));
        Assert.ThrowsExactly<InvalidDataException>(() => LyricMovieCaptions.Read(strings, frames[..^LAST], header));
        frames[^LAST]++;
        Assert.ThrowsExactly<InvalidDataException>(() => LyricMovieCaptions.Read(strings, frames, header));
        frames[^LAST]--;
        Array.Clear(header, RATE, WORD);
        Assert.ThrowsExactly<InvalidDataException>(() => LyricMovieCaptions.Read(strings, frames, header));
    }
}
