using System.Buffers.Binary;
using Boom.Remake.Images;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class DdsAtlasChecks
{
    private const int HEADER = 128, STRUCTURE = 124, FORMAT_BYTES = 32, FLAGS = 8, SIZE = 4, HEIGHT = 12, WIDTH = 16, PITCH = 20;
    private const int FORMAT = 76, FORMAT_FLAGS = 80, FOUR_CC = 84, BITS = 88, RED = 92, GREEN = 96, BLUE = 100, ALPHA = 104;
    private const int START = 0, ONE = 1, TWO = 2, ROW_BYTES = 4, PADDED = 8;
    private const uint BGRA = 0x41, RED_MASK = 0xff0000, GREEN_MASK = 0xff00, BLUE_MASK = 0xff, ALPHA_MASK = 0xff000000;
    private static readonly byte[] MAGIC = "DDS "u8.ToArray();
    private static readonly byte[] ROWS = [3, 21, 180, 0, 9, 9, 9, 9, 55, 8, 230, 115, 9, 9, 9, 9];
    private static readonly byte[] RGBA = [180, 21, 3, 0, 230, 8, 55, 115];

    [TestMethod]
    public void PreservesHiddenRgbAndTranslucentPixelsIgnoringRowPadding()
    {
        var data = _Fixture();
        var atlas = DdsAtlas.Decode(data);
        Assert.AreEqual(ONE, atlas.Width);
        Assert.AreEqual(TWO, atlas.Height);
        CollectionAssert.AreEqual(RGBA, atlas.Rgba);
        CollectionAssert.AreEqual(RGBA, PngImage.Decode(PngImage.Encode(atlas)).Rgba);
    }

    [TestMethod]
    public void ReadsContiguousRowsWhenPitchIsUnspecified()
    {
        var data = _Fixture();
        _Write(data, FLAGS, START);
        _Write(data, PITCH, START);
        data.AsSpan(HEADER + PADDED, ROW_BYTES).CopyTo(data.AsSpan(HEADER + ROW_BYTES));
        CollectionAssert.AreEqual(RGBA, DdsAtlas.Decode(data.AsSpan(START, HEADER + PADDED)).Rgba);
    }

    [TestMethod]
    [DataRow(WIDTH, 0u)]
    [DataRow(HEIGHT, uint.MaxValue)]
    [DataRow(PITCH, 2u)]
    [DataRow(PITCH, uint.MaxValue)]
    [DataRow(FOUR_CC, 1u)]
    [DataRow(RED, BLUE_MASK)]
    public void RejectsMalformedOrUnsupportedHeaders(int field, uint value)
    {
        var data = _Fixture();
        _Write(data, field, value);
        Assert.ThrowsExactly<InvalidDataException>(() => DdsAtlas.Decode(data));
    }

    private static byte[] _Fixture()
    {
        var data = new byte[HEADER + ROWS.Length];
        MAGIC.CopyTo(data, START);
        _Write(data, SIZE, STRUCTURE);
        _Write(data, FLAGS, PADDED);
        _Write(data, WIDTH, ONE);
        _Write(data, HEIGHT, TWO);
        _Write(data, PITCH, PADDED);
        _Write(data, FORMAT, FORMAT_BYTES);
        _Write(data, FORMAT_FLAGS, BGRA);
        _Write(data, BITS, FORMAT_BYTES);
        _Write(data, RED, RED_MASK);
        _Write(data, GREEN, GREEN_MASK);
        _Write(data, BLUE, BLUE_MASK);
        _Write(data, ALPHA, ALPHA_MASK);
        ROWS.CopyTo(data, HEADER);
        return data;
    }

    private static void _Write(byte[] data, int field, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(field), value);
}
