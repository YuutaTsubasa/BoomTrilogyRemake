using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class Fsb5BankChecks
{
    public enum ByteField
    {
        Signature = 0, Version = 4, SampleCount = 8, HeadersLength = 12, NamesLength = 16, AudioLength = 20, Codec = 24,
        ModeFrames = 64, RateChunkLength = 68, LoopLast = 84, CoefficientChunkLength = 88,
        NextSampleOffset = 138, FirstNameOffset = 242, SecondNameEnd = 253
    }

    private sealed class CountedStream(byte[] data) : MemoryStream(data)
    {
        public int BytesRead { get; private set; }
        public override int Read(Span<byte> buffer)
        {
            var read = base.Read(buffer);
            BytesRead += read;
            return read;
        }
    }

    private const string HEADER = "465342350100000002000000b60000000c00000030000000060000000000000000000000000000000000000000000000000000000000000000000000";
    private const string MONO_HEADER = "110000000c00000009000004007d00001100000601000000020000005c00000e";
    private const string STEREO_HEADER = "a100000008000000b800000e", NAMES = "080000000a00000041004200";
    private const string AUDIO = "0012300000000000000000000000000000000000000000000000000000000000001201f8000000000000000000000000";
    private const string FIRST = "A", SECOND = "B", LOWERCASE = "a", ABSENT = "X";
    private const int CHANNEL_METADATA = 46, STEREO = 2, MONO = 1, RATE = 32000, LOOP_START = 1, LOOP_END = 3;
    private const int SECOND_NAME = 252;
    private static readonly short[] MONO_PCM = [1, 2, 3], STEREO_PCM = [1, -2, 2, -16];

    [TestMethod]
    public void ReadsNamedLoopsAndAdvancesToNextAlignedSample()
    {
        var bank = new Fsb5DspBank(Fixture());
        CollectionAssert.AreEqual(new[] { FIRST, SECOND }, bank.Names.ToArray());
        var mono = bank.ReadSample(LOWERCASE);
        Assert.AreEqual(RATE, mono.SampleRate);
        Assert.AreEqual(MONO, mono.Channels);
        Assert.AreEqual(new SampleLoop(LOOP_START, LOOP_END), mono.Loop);
        CollectionAssert.AreEqual(MONO_PCM, mono.Samples);
        var stereo = bank.ReadSample(SECOND);
        Assert.AreEqual(STEREO, stereo.Channels);
        Assert.IsNull(stereo.Loop);
        CollectionAssert.AreEqual(STEREO_PCM, stereo.Samples);
        var missing = Assert.ThrowsExactly<InvalidDataException>(() => bank.ReadSample(ABSENT));
        Assert.Contains(ABSENT, missing.Message);
    }

    [TestMethod]
    public void FirstSampleWinsWhenNamesRepeatIgnoringCase()
    {
        var bytes = Fixture();
        bytes[SECOND_NAME] = (byte)LOWERCASE.Single();
        var bank = new Fsb5DspBank(bytes);
        Assert.AreEqual(FIRST, bank.Names.Single());
        CollectionAssert.AreEqual(MONO_PCM, bank.ReadSample(FIRST).Samples);
    }

    [TestMethod]
    public void ReadsOnlyTheMetadataAndRequestedBlocksWithinAnEmbeddedBank()
    {
        const int PREFIX = 7, SUFFIX = 4, SKIPPED_AUDIO_BYTES = 40;
        var bank = Fixture();
        using var stream = new CountedStream([.. new byte[PREFIX], .. bank, .. new byte[SUFFIX]]);
        stream.Position = PREFIX;
        var wave = Fsb5DspBank.ReadSample(stream, bank.Length, FIRST);
        CollectionAssert.AreEqual(MONO_PCM, wave.Samples);
        Assert.AreEqual(bank.Length - SKIPPED_AUDIO_BYTES, stream.BytesRead);
        stream.Position = PREFIX;
        Assert.ThrowsExactly<InvalidDataException>(() => Fsb5DspBank.ReadSample(stream, bank.Length - SUFFIX, SECOND));
    }

    [TestMethod]
    [DataRow(ByteField.Signature, 0)]
    [DataRow(ByteField.Version, 0)]
    [DataRow(ByteField.SampleCount, 50)]
    [DataRow(ByteField.HeadersLength, 1)]
    [DataRow(ByteField.NamesLength, 0)]
    [DataRow(ByteField.AudioLength, 1)]
    [DataRow(ByteField.Codec, 9)]
    [DataRow(ByteField.ModeFrames, 252)]
    [DataRow(ByteField.RateChunkLength, 7)]
    [DataRow(ByteField.LoopLast, 3)]
    [DataRow(ByteField.CoefficientChunkLength, 10)]
    [DataRow(ByteField.NextSampleOffset, 33)]
    [DataRow(ByteField.FirstNameOffset, 1)]
    [DataRow(ByteField.SecondNameEnd, 1)]
    public void RejectsBrokenBankBoundaries(ByteField field, int value)
    {
        var bytes = Fixture();
        bytes[(int)field] = checked((byte)value);
        Assert.ThrowsExactly<InvalidDataException>(() => new Fsb5DspBank(bytes));
    }

    internal static byte[] Fixture() =>
        [.. Convert.FromHexString(HEADER + MONO_HEADER), .. new byte[CHANNEL_METADATA], .. Convert.FromHexString(STEREO_HEADER),
         .. new byte[STEREO * CHANNEL_METADATA], .. Convert.FromHexString(NAMES + AUDIO)];
}
