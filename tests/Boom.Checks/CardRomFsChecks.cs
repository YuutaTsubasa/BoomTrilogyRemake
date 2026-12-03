using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Assets.Handheld;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CardRomFsChecks
{
    private const int SECTOR = 512, CARD_SECTORS = 4, PARTITION_SECTORS = 3, ROM_SECTORS = 2, START = 1;
    private const int MAGIC = 0x100, GAME = 0x120, GAME_SIZE = 0x124, PRODUCT = 0x150;
    private const int UNIT_EXPONENT = 0x18e, FLAGS = 0x18f, ROM = 0x1b0, ROM_SIZE = 0x1b4;
    private const byte PLAINTEXT = 4, NO_FILES = 6, ENCRYPTED = 0;
    private const string NCSD = "NCSD", NCCH = "NCCH", IVFC = "IVFC", CODE = "TEST-CARD";

    [TestMethod]
    public void FindsRomFsAndLeavesTheCallerOwnedStreamOpen()
    {
        using var card = new MemoryStream(Image());
        Assert.AreEqual(new CardRomFs(CODE, SECTOR * ROM_SECTORS, SECTOR * ROM_SECTORS), CardRomFs.Read(card));
        Assert.IsTrue(card.CanRead);
    }

    [TestMethod]
    [DataRow(UNIT_EXPONENT)]
    [DataRow(SECTOR + UNIT_EXPONENT)]
    public void ChecksTheMediaUnitsBeforeScalingOffsets(int field)
    {
        var bytes = Image();
        bytes[field] = START;
        using var card = new MemoryStream(bytes);
        Assert.ThrowsExactly<InvalidDataException>(() => CardRomFs.Read(card));
    }

    [TestMethod]
    [DataRow(GAME_SIZE)]
    [DataRow(SECTOR + ROM_SIZE)]
    public void RefusesRangesBeyondTheContainingImage(int sizeField)
    {
        var bytes = Image();
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(sizeField), uint.MaxValue);
        using var card = new MemoryStream(bytes);
        Assert.ThrowsExactly<InvalidDataException>(() => CardRomFs.Read(card));
    }

    [TestMethod]
    [DataRow(ENCRYPTED)]
    [DataRow(NO_FILES)]
    public void RequiresAReadableRomFs(byte partitionFlags)
    {
        var bytes = Image();
        bytes[SECTOR + FLAGS] = partitionFlags;
        using var card = new MemoryStream(bytes);
        Assert.ThrowsExactly<InvalidDataException>(() => CardRomFs.Read(card));
    }

    private const uint NO_EXTRA_SECTORS = 0;

    internal static byte[] Image(string productCode = CODE, uint extraSectors = NO_EXTRA_SECTORS)
    {
        var bytes = new byte[(CARD_SECTORS + extraSectors) * SECTOR];
        Encoding.ASCII.GetBytes(NCSD, bytes.AsSpan(MAGIC));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(GAME), START);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(GAME_SIZE), PARTITION_SECTORS + extraSectors);
        var partition = bytes.AsSpan(SECTOR);
        Encoding.ASCII.GetBytes(NCCH, partition[MAGIC..]);
        Encoding.ASCII.GetBytes(productCode, partition[PRODUCT..]);
        partition[FLAGS] = PLAINTEXT;
        BinaryPrimitives.WriteUInt32LittleEndian(partition[ROM..], START);
        BinaryPrimitives.WriteUInt32LittleEndian(partition[ROM_SIZE..], ROM_SECTORS + extraSectors);
        Encoding.ASCII.GetBytes(IVFC, partition[SECTOR..]);
        return bytes;
    }
}
