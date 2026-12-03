using System.Buffers.Binary;
using Boom.Remake.Images;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class CtpkTextureChecks
{
    public enum Field { Magic = 0, Version = 4, Count = 6, Data = 8, AreaLength = 12, EntryLength = 36, Offset = 40, Format = 44, Width = 48, Height = 50, Mips = 52 }
    private const int HEADER = 64, ENTRY_PREFIX = 8, TILE = 8, TWO_TILES = 16, COMPONENTS = 4;
    private const int FIRST = 0, NEXT = 1, SECOND_HALF = 2, MORTON_X1_Y1 = 3, MORTON_X0_Y7 = 42, BOTTOM = 7;
    private const uint RGBA8 = 0, ETC1 = 12, ETC1A4 = 13;
    private const int ETC_COLOR = 8, ETC_WITH_ALPHA = 16, SUB_BLOCKS = 4;
    private static readonly byte[] MAGIC = "CTPK"u8.ToArray(), ABGR = [1, 25, 96, 170], EXPECTED = [170, 96, 25, 1];
    private static readonly byte[] ETC = [0, 0, 1, 0, 0, 0x12, 0x34, 0x56], ALPHAS = [0xa1, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] SIGNED = [83, 49, 15, 17], POSITIVE = [87, 53, 19, 170], TRANSPARENT = [104, 70, 36, 0];
    private static readonly byte[] DIFFERENTIAL = [0, 0, 0, 0, 3, 0x79, 0x7f, 0x83], FIRST_COLOR = [134, 125, 125, 255], SECOND_COLOR = [158, 117, 134, 255];
    private static readonly byte[] WRAPPING = [0, 0, 0, 0, 2, 0, 7, 0xf9], WRAPPED = [2, 255, 2, 255];

    [TestMethod]
    public void ReadsMortonOrderedAbgrTexelsAcrossTilesWithTheirAlpha()
    {
        var data = new byte[TWO_TILES * TILE * COMPONENTS];
        Array.ForEach(new[] { MORTON_X1_Y1, MORTON_X0_Y7, TILE * TILE }, at => ABGR.CopyTo(data, at * COMPONENTS));
        var image = CtpkTexture.Decode(_Container(RGBA8, TWO_TILES, TILE, data));
        CollectionAssert.AreEqual(EXPECTED, _Pixel(image, NEXT, NEXT));
        CollectionAssert.AreEqual(EXPECTED, _Pixel(image, FIRST, BOTTOM));
        CollectionAssert.AreEqual(EXPECTED, _Pixel(image, TILE, FIRST));
        CollectionAssert.AreEqual(new byte[COMPONENTS], _Pixel(image, NEXT, FIRST));
    }

    [TestMethod]
    public void PreservesColorAndIndependentColumnMajorAlphaInEtc1A4()
    {
        var data = new byte[SUB_BLOCKS * ETC_WITH_ALPHA];
        ALPHAS.CopyTo(data, FIRST);
        ETC.CopyTo(data, ETC_COLOR);
        var image = CtpkTexture.Decode(_Container(ETC1A4, TILE, TILE, data));
        CollectionAssert.AreEqual(SIGNED, _Pixel(image, FIRST, FIRST));
        CollectionAssert.AreEqual(POSITIVE, _Pixel(image, FIRST, NEXT));
        CollectionAssert.AreEqual(TRANSPARENT, _Pixel(image, SECOND_HALF, FIRST));
    }

    [TestMethod]
    public void DecodesDifferentialColorsAndHorizontalSubblocks()
    {
        var data = new byte[SUB_BLOCKS * ETC_COLOR];
        DIFFERENTIAL.CopyTo(data, ETC_COLOR);
        var image = CtpkTexture.Decode(_Container(ETC1, TILE, TILE, data));
        CollectionAssert.AreEqual(FIRST_COLOR, _Pixel(image, SUB_BLOCKS, FIRST));
        CollectionAssert.AreEqual(SECOND_COLOR, _Pixel(image, SUB_BLOCKS, SECOND_HALF));
    }

    [TestMethod]
    public void UsesTheLowFiveBitsWhenDifferentialChannelsWrap()
    {
        var data = new byte[SUB_BLOCKS * ETC_COLOR];
        WRAPPING.CopyTo(data, FIRST);
        var image = CtpkTexture.Decode(_Container(ETC1, TILE, TILE, data));
        CollectionAssert.AreEqual(WRAPPED, _Pixel(image, SECOND_HALF, FIRST));
    }

    [TestMethod]
    [DataRow(Field.Magic, 0)]
    [DataRow(Field.Version, 2)]
    [DataRow(Field.Count, 2)]
    [DataRow(Field.Data, 1)]
    [DataRow(Field.EntryLength, 1)]
    [DataRow(Field.Offset, 255)]
    [DataRow(Field.Format, 2)]
    [DataRow(Field.Width, 7)]
    [DataRow(Field.Mips, 0)]
    public void RejectsUnusableTextureHeaders(Field field, int value)
    {
        var file = _Container(ETC1, TILE, TILE, new byte[SUB_BLOCKS * ETC_COLOR]);
        file[(int)field] = (byte)value;
        Assert.ThrowsExactly<InvalidDataException>(() => CtpkTexture.Decode(file));
    }

    private static byte[] _Pixel(RgbaImage image, int x, int y) => image.Rgba.AsSpan((y * image.Width + x) * COMPONENTS, COMPONENTS).ToArray();

    private static byte[] _Container(uint format, ushort width, ushort height, byte[] data)
    {
        var file = new byte[HEADER + ENTRY_PREFIX + data.Length];
        MAGIC.CopyTo(file, FIRST);
        file[(int)Field.Version] = NEXT;
        file[(int)Field.Count] = NEXT;
        file[(int)Field.Mips] = NEXT;
        Word(Field.Data, HEADER);
        Word(Field.AreaLength, (uint)(ENTRY_PREFIX + data.Length));
        Word(Field.Offset, ENTRY_PREFIX);
        Word(Field.EntryLength, (uint)data.Length);
        Word(Field.Format, format);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan((int)Field.Width), width);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan((int)Field.Height), height);
        data.CopyTo(file, HEADER + ENTRY_PREFIX);
        return file;

        void Word(Field field, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan((int)field), value);
    }
}
