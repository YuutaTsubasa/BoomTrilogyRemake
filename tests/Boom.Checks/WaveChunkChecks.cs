using System.Buffers.Binary;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class WaveChunkChecks
{
    private const int SIZE = 4, RIFF_OVERHEAD = 8, RATE = 8000, CHANNELS = 1, START = 0, END = 2;
    private const string RIFF = "524946460000000057415645";
    private const string FORMAT = "666d74201000000001000100401f0000803e000002001000";
    private const string EXTENDED = "666d74201200000001000100401f0000803e0000020010000000";
    private const string DATA = "64617461040000000080ff7f", EMPTY = "6461746100000000";
    private const string JUNK = "4a554e4b01000000ff00", LIST = "4c49535404000000494e464f";
    private const string LOOP = "736d706c3c0000000000000000000000000000003c0000000000000000000000000000000100000000000000"
        + "000000000000000000000000010000000000000000000000";
    private const string TUNING = "0000000000000000000000003c000000000000000000000000000000";
    private const string NO_LOOPS = "736d706c24000000" + TUNING + "0000000000000000";
    private const string NO_LOOPS_WITH_DATA = "736d706c25000000" + TUNING + "0000000001000000ff00";
    private static readonly short[] SAMPLES = [short.MinValue, short.MaxValue];

    [TestMethod]
    [DataRow(JUNK + FORMAT + LIST + DATA + LOOP)]
    [DataRow(EXTENDED + LOOP + DATA + JUNK)]
    [DataRow(FORMAT + DATA + LIST + LOOP + JUNK)]
    public void MetadataPreservesPcmAndLoop(string chunks)
    {
        var input = _Wave(chunks);
        Check(PcmWaveReader.Read(input));
        Check(PcmWaveReader.Read(input.AsSpan()));

        static void Check(PcmWave wave)
        {
            Assert.AreEqual(RATE, wave.SampleRate);
            Assert.AreEqual(CHANNELS, wave.Channels);
            CollectionAssert.AreEqual(SAMPLES, wave.Samples);
            Assert.AreEqual(new SampleLoop(START, END), wave.Loop);
        }
    }

    [TestMethod]
    [DataRow(FORMAT + DATA + NO_LOOPS)]
    [DataRow(FORMAT + NO_LOOPS_WITH_DATA + DATA)]
    public void SamplerWithNoLoopsPreservesTheEntireWave(string chunks)
    {
        var input = _Wave(chunks);
        Check(PcmWaveReader.Read(input));
        Check(PcmWaveReader.Read(input.AsSpan()));

        static void Check(PcmWave wave)
        {
            Assert.IsNull(wave.Loop);
            CollectionAssert.AreEqual(SAMPLES, wave.Samples);
        }
    }

    [TestMethod]
    [DataRow(FORMAT + DATA + "736d706c24000000" + TUNING + "0100000000000000")]
    [DataRow(FORMAT + DATA + "736d706c24000000" + TUNING + "0000000001000000")]
    [DataRow(FORMAT + DATA + EMPTY)]
    [DataRow(FORMAT + FORMAT + DATA)]
    [DataRow(FORMAT + DATA + LOOP + LOOP)]
    [DataRow(FORMAT + DATA + "4a554e4b01000000ff")]
    [DataRow(FORMAT + DATA + "4a554e4bffffffff")]
    [DataRow(FORMAT + DATA + "4a55")]
    [DataRow(LIST + DATA)]
    [DataRow(FORMAT + JUNK)]
    [DataRow(DATA + FORMAT)]
    public void RejectsAmbiguousOrIncompleteChunks(string chunks)
    {
        var input = _Wave(chunks);
        Assert.ThrowsExactly<InvalidDataException>(() => PcmWaveReader.Read(input));
        Assert.ThrowsExactly<InvalidDataException>(() => PcmWaveReader.Read(input.AsSpan()));
    }

    private static byte[] _Wave(string chunks)
    {
        var input = Convert.FromHexString(RIFF + chunks);
        BinaryPrimitives.WriteInt32LittleEndian(input.AsSpan(SIZE), input.Length - RIFF_OVERHEAD);
        return input;
    }
}
