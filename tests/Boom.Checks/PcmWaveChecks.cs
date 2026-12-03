using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class PcmWaveChecks
{
    private const int RATE = 8000, MONO = 1, STEREO = 2, FIRST = 1, END = 3;
    private const int NO_CHANNELS = 0, NO_SAMPLE_RATE = 0;
    private const long EMPTY_LENGTH = 0;
    private const string ONE_SHOT = "524946462800000057415645666d74201000000001000100401f0000803e00000200100064617461040000000080ff7f";
    private const string LOOPED = "524946467400000057415645666d74201000000001000200401f0000007d000004001000646174610c000000ffff0100feff0200fdff0300"
        + "736d706c3c000000000000000000000048e801003c0000000000000000000000000000000100000000000000000000000000000001000000020000000000000000000000";
    private static readonly short[] FRAMES = [-1, 1, -2, 2, -3, 3];

    [TestMethod]
    public void MonoEffectHasOnlyFormatAndData()
    {
        using var stream = new MemoryStream();
        PcmWaveWriter.Write(stream, RATE, MONO, [short.MinValue, short.MaxValue]);
        CollectionAssert.AreEqual(Convert.FromHexString(ONE_SHOT), stream.ToArray());
        Assert.IsTrue(stream.CanWrite);
    }

    [TestMethod]
    public void StereoLoopUsesInclusiveFrameIndices()
    {
        using var stream = new MemoryStream();
        PcmWaveWriter.Write(stream, RATE, STEREO, FRAMES, new(FIRST, END));
        CollectionAssert.AreEqual(Convert.FromHexString(LOOPED), stream.ToArray());
    }

    [TestMethod]
    [DataRow(-1, 1)]
    [DataRow(1, 1)]
    [DataRow(1, 4)]
    public void InvalidLoopLeavesStreamUntouched(int start, int end)
    {
        using var stream = new MemoryStream();
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PcmWaveWriter.Write(stream, RATE, STEREO, FRAMES, new(start, end)));
        Assert.AreEqual(EMPTY_LENGTH, stream.Length);
    }

    [TestMethod]
    public void InvalidFormatLeavesStreamUntouched()
    {
        using var stream = new MemoryStream();
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PcmWaveWriter.Write(stream, RATE, NO_CHANNELS, FRAMES));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PcmWaveWriter.Write(stream, NO_SAMPLE_RATE, MONO, FRAMES));
        Assert.ThrowsExactly<ArgumentException>(() => PcmWaveWriter.Write(stream, RATE, STEREO, [short.MaxValue]));
        Assert.ThrowsExactly<OverflowException>(() => PcmWaveWriter.Write(stream, int.MaxValue, STEREO, FRAMES));
        Assert.AreEqual(EMPTY_LENGTH, stream.Length);
    }
}
