using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Boom.Remake.Assets.WiiU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class WudPartitionChecks
{
    private const int TABLE = 0x18000, SECTOR = 0x8000, ENTRY = 0x800, COUNT = 0x1c, SECTOR_FIELD = 0x20;
    private const int KEY_BYTES = 16, SECTOR_INDEX = 4, TOTAL_SECTORS = 5, ONE_ENTRY = 1;
    private const uint MAGIC = 0xcca6e67b;
    private const string NAME = "GM-test";

    [TestMethod]
    public void ReadsNamesAndBigEndianSectorOffsets()
    {
        using var image = _Image(ONE_ENTRY, SECTOR_INDEX);
        var partition = WudPartition.Read(image, new byte[KEY_BYTES]).Single();
        Assert.AreEqual(new WudPartition(NAME, (long)SECTOR * SECTOR_INDEX), partition);
    }

    [TestMethod]
    [DataRow(int.MaxValue, SECTOR_INDEX)]
    [DataRow(ONE_ENTRY, TOTAL_SECTORS)]
    public void RejectsInvalidCountsAndMissingPartitions(int count, int index)
    {
        using var image = _Image(count, index);
        Assert.ThrowsExactly<InvalidDataException>(() => WudPartition.Read(image, new byte[KEY_BYTES]));
    }

    [TestMethod]
    public void ReportsMismatchingDiscKey()
    {
        using var image = _Image(ONE_ENTRY, SECTOR_INDEX);
        var wrong = Enumerable.Repeat(byte.MaxValue, KEY_BYTES).ToArray();
        Assert.ThrowsExactly<InvalidDataException>(() => WudPartition.Read(image, wrong));
    }

    private static MemoryStream _Image(int count, int index)
    {
        var plain = new byte[SECTOR];
        BinaryPrimitives.WriteUInt32BigEndian(plain, MAGIC);
        BinaryPrimitives.WriteInt32BigEndian(plain.AsSpan(COUNT), count);
        Encoding.ASCII.GetBytes(NAME, plain.AsSpan(ENTRY));
        BinaryPrimitives.WriteInt32BigEndian(plain.AsSpan(ENTRY + SECTOR_FIELD), index);
        using var aes = Aes.Create();
        aes.Key = new byte[KEY_BYTES];
        var bytes = new byte[TOTAL_SECTORS * SECTOR];
        aes.EncryptCbc(plain, new byte[KEY_BYTES], PaddingMode.None).CopyTo(bytes, TABLE);
        return new(bytes);
    }
}
