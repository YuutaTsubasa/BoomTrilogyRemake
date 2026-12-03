using System.Buffers.Binary;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HcaTimingChecks
{
    private const int START = 0, ONE = 1, TWO = 2, HEADER = 64, SIZE = 6, FORMAT = 8, CHANNELS = 12, RATE = 14, BLOCKS = 16;
    private const int DELAY = 20, PAD = 22, COMPRESSION = 24, BLOCK_BYTES = 28, METADATA = 40, LOOP_END = 48, SKIP = 52, TAIL = 54;
    private const int RATE_HZ = 32000, SKIP_FRAMES = 31, PADDING = 12, SAMPLES = 1024, BLOCK_SIZE = 8, DECODED = TWO * SAMPLES - SKIP_FRAMES - PADDING;
    private static readonly byte[] MAGIC = "HCA\0"u8.ToArray(), FMT = "fmt\0"u8.ToArray(), COMP = "comp"u8.ToArray(), LOOP = "loop"u8.ToArray(), COMMENT = "comm"u8.ToArray();

    [TestMethod]
    public void TrimsCodecDelayAndPaddingAndConvertsLoopToExclusivePcmFrames()
    {
        var data = _Track();
        var timing = HcaTiming.Read(data);
        Assert.AreEqual(new HcaTiming(RATE_HZ, TWO, SKIP_FRAMES, DECODED, PADDING, data.Length, new(START, DECODED)), timing);
        COMMENT.CopyTo(data, METADATA);
        LOOP.CopyTo(data, LOOP_END);
        Assert.IsNull(HcaTiming.Read(data).Loop);
    }

    [TestMethod]
    public void RejectsTruncatedBlocksAndLoopPastThePcmEnd()
    {
        var data = _Track();
        Assert.ThrowsExactly<InvalidDataException>(() => HcaTiming.Read(data.AsSpan(START, data.Length - ONE)));
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(TAIL), START);
        Assert.ThrowsExactly<InvalidDataException>(() => HcaTiming.Read(data));
        data[CHANNELS] = START;
        Assert.ThrowsExactly<InvalidDataException>(() => HcaTiming.Read(data));
    }

    private static byte[] _Track()
    {
        var data = new byte[HEADER + TWO * BLOCK_SIZE];
        MAGIC.CopyTo(data, START);
        FMT.CopyTo(data, FORMAT);
        COMP.CopyTo(data, COMPRESSION);
        LOOP.CopyTo(data, METADATA);
        data[CHANNELS] = TWO;
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(SIZE), HEADER);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(RATE), RATE_HZ);
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(BLOCKS), TWO);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(DELAY), SKIP_FRAMES);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(PAD), PADDING);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(BLOCK_BYTES), BLOCK_SIZE);
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(LOOP_END), ONE);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(SKIP), SKIP_FRAMES);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(TAIL), PADDING);
        return data;
    }
}
