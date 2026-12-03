using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class PcmPlaybackChecks
{
    private const int RATE = 8000, STEREO = 2, ONE_FRAME = 1, TWO_FRAMES = 2, ALL_FRAMES = 4;
    private const int LOOP_START = 1, LOOP_END = 3, EMPTY_REQUEST = 0;
    private static readonly short[] FRAMES = [-1, 1, -2, 2, -3, 3, -4, 4];
    private static readonly short[] INTRO_AND_LOOP = [-1, 1, -2, 2, -3, 3], LOOP = [-2, 2, -3, 3];

    [TestMethod]
    public void FillCrossesLoopBoundariesAndSharesTheNextCursor()
    {
        const int OUTPUT_FRAMES = 8;
        var player = PcmPlayback.Repeat(_Bundled(new(LOOP_START, LOOP_END)));
        var buffer = new short[STEREO * OUTPUT_FRAMES];
        Assert.AreEqual(OUTPUT_FRAMES, player.Fill(buffer));
        short[] expected = [.. INTRO_AND_LOOP, .. LOOP, .. LOOP, .. LOOP[..STEREO]];
        CollectionAssert.AreEqual(expected, buffer);
        CollectionAssert.AreEqual(LOOP[STEREO..], player.Next(ONE_FRAME).ToArray());
    }

    [TestMethod]
    public void ShortOneShotLeavesTheRestOfTheBufferUntouched()
    {
        var player = PcmPlayback.PlayOnce(_Bundled(null));
        var buffer = new short[FRAMES.Length + STEREO];
        Array.Fill(buffer, short.MaxValue);
        Assert.AreEqual(ALL_FRAMES, player.Fill(buffer));
        CollectionAssert.AreEqual(FRAMES, buffer[..FRAMES.Length]);
        Assert.AreEqual(short.MaxValue, buffer[FRAMES.Length]);
        Assert.AreEqual(EMPTY_REQUEST, player.Fill(buffer));
        Assert.AreEqual(EMPTY_REQUEST, player.Fill([]));
    }

    [TestMethod]
    public void OneShotIncludesTailAndCanRetriggerIndependently()
    {
        var wave = _Bundled(new(LOOP_START, LOOP_END));
        var first = PcmPlayback.PlayOnce(wave);
        CollectionAssert.AreEqual(FRAMES[..STEREO], first.Next(ONE_FRAME).ToArray());
        CollectionAssert.AreEqual(FRAMES, PcmPlayback.PlayOnce(wave).Next(int.MaxValue).ToArray());
        CollectionAssert.AreEqual(FRAMES[STEREO..], first.Next(ALL_FRAMES).ToArray());
        Assert.IsTrue(first.Next(ONE_FRAME).IsEmpty);
    }

    [TestMethod]
    public void RepeatPlaysIntroThenOnlyWholeStereoLoopFrames()
    {
        var player = PcmPlayback.Repeat(_Bundled(new(LOOP_START, LOOP_END)));
        CollectionAssert.AreEqual(INTRO_AND_LOOP, player.Next(int.MaxValue).ToArray());
        CollectionAssert.AreEqual(LOOP[..STEREO], player.Next(ONE_FRAME).ToArray());
        CollectionAssert.AreEqual(LOOP[STEREO..], player.Next(TWO_FRAMES).ToArray());
        CollectionAssert.AreEqual(LOOP, player.Next(TWO_FRAMES).ToArray());
    }

    [TestMethod]
    public void RepeatWithoutSamplerRestartsAtFirstFrame()
    {
        var player = PcmPlayback.Repeat(_Bundled(null));
        CollectionAssert.AreEqual(FRAMES, player.Next(ALL_FRAMES).ToArray());
        CollectionAssert.AreEqual(FRAMES, player.Next(ALL_FRAMES).ToArray());
    }

    [TestMethod]
    public void EmptyClipsFinishInEitherMode()
    {
        var empty = new PcmWave(RATE, STEREO, [], null);
        Assert.IsTrue(PcmPlayback.PlayOnce(empty).Next(ONE_FRAME).IsEmpty);
        Assert.IsTrue(PcmPlayback.Repeat(empty).Next(ONE_FRAME).IsEmpty);
    }

    [TestMethod]
    public void EmptyRequestIsRejectedWithoutAdvancing()
    {
        var player = PcmPlayback.PlayOnce(_Bundled(null));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => player.Next(EMPTY_REQUEST));
        CollectionAssert.AreEqual(FRAMES, player.Next(ALL_FRAMES).ToArray());
    }

    private static PcmWave _Bundled(SampleLoop? loop)
    {
        using var stream = new MemoryStream();
        PcmWaveWriter.Write(stream, RATE, STEREO, FRAMES, loop);
        return PcmWaveReader.Read(stream.ToArray());
    }
}
