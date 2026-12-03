using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class PcmWaveChecks
{
    public enum StereoFixtureField
    {
        RiffSize = 4,
        FormatSize = 16,
        Channels = 22,
        ByteRate = 28,
        BlockAlign = 32,
        DataSize = 40,
        SamplerTag = 56,
        LoopCount = 92,
        SamplerDataSize = 96,
        LoopType = 104,
        LoopStart = 108,
        LoopEnd = 112,
        LoopFraction = 116,
        PlayCount = 120
    }

    private const int RATE = 8000, MONO = 1, STEREO = 2, FIRST = 1, END = 3;
    private const int NO_CHANNELS = 0, NO_SAMPLE_RATE = 0;
    private const long EMPTY_LENGTH = 0;
    private const string ONE_SHOT = "524946462800000057415645666d74201000000001000100401f0000803e00000200100064617461040000000080ff7f";
    private const string LOOPED = "524946467400000057415645666d74201000000001000200401f0000007d000004001000646174610c000000ffff0100feff0200fdff0300"
        + "736d706c3c000000000000000000000048e801003c0000000000000000000000000000000100000000000000000000000000000001000000020000000000000000000000";
    private static readonly short[] FRAMES = [-1, 1, -2, 2, -3, 3];

    [TestMethod]
    public void ReadsIndependentMonoAndLoopedStereoFixtures()
    {
        var mono = PcmWaveReader.Read(Convert.FromHexString(ONE_SHOT));
        Assert.AreEqual(MONO, mono.Channels);
        Assert.AreEqual(RATE, mono.SampleRate);
        Assert.IsNull(mono.Loop);
        CollectionAssert.AreEqual(new short[] { short.MinValue, short.MaxValue }, mono.Samples);
        var stereo = PcmWaveReader.Read(Convert.FromHexString(LOOPED));
        Assert.AreEqual(STEREO, stereo.Channels);
        Assert.AreEqual(RATE, stereo.SampleRate);
        Assert.AreEqual(new SampleLoop(FIRST, END), stereo.Loop);
        CollectionAssert.AreEqual(FRAMES, stereo.Samples);
    }

    [TestMethod]
    public void EmptyPcmCanRoundTrip()
    {
        using var stream = new MemoryStream();
        PcmWaveWriter.Write(stream, RATE, MONO, []);
        var clip = PcmWaveReader.Read(stream.ToArray());
        CollectionAssert.AreEqual(Array.Empty<short>(), clip.Samples);
        Assert.IsNull(clip.Loop);
    }

    [TestMethod]
    [DataRow(StereoFixtureField.RiffSize, 0)]
    [DataRow(StereoFixtureField.FormatSize, 0)]
    [DataRow(StereoFixtureField.Channels, 0)]
    [DataRow(StereoFixtureField.ByteRate, 1)]
    [DataRow(StereoFixtureField.BlockAlign, 1)]
    [DataRow(StereoFixtureField.DataSize, 11)]
    [DataRow(StereoFixtureField.DataSize, 255)]
    [DataRow(StereoFixtureField.SamplerTag, 0)]
    [DataRow(StereoFixtureField.LoopCount, 2)]
    [DataRow(StereoFixtureField.SamplerDataSize, 1)]
    [DataRow(StereoFixtureField.LoopType, 1)]
    [DataRow(StereoFixtureField.LoopStart, 3)]
    [DataRow(StereoFixtureField.LoopEnd, 3)]
    [DataRow(StereoFixtureField.LoopFraction, 1)]
    [DataRow(StereoFixtureField.PlayCount, 1)]
    public void CorruptHeaderFrameOrLoopFails(StereoFixtureField field, int replacement)
    {
        var bytes = Convert.FromHexString(LOOPED);
        bytes[(int)field] = (byte)replacement;
        Assert.ThrowsExactly<InvalidDataException>(() => PcmWaveReader.Read(bytes));
    }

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
