using System.Buffers.Binary;
using System.Security.Cryptography;
using Boom.Remake.Assets.WiiU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class WudVolumeChecks
{
    private const int SECTOR = 0x8000, VOLUME_START = SECTOR, TABLE_SECTOR = 2, IMAGE_SECTORS = 4, KEY_BYTES = 16;
    private const int SECTOR_FIELD = 4, SIZE_FIELD = 0x14, LOCATION_FIELD = 0x18, SECTION_COUNT = 8;
    private const int HEADER = 32, SECTION_BYTES = 32, ENTRY_BYTES = 16, COUNT_FIELD = 8, DIRECTORY = 1, FIRST = 0;
    private const int ROOT = HEADER + SECTION_BYTES, FILE = ROOT + ENTRY_BYTES, NAME = FILE + ENTRY_BYTES;
    private const int TOTAL_ENTRIES = 2, ONE_SECTION = 1, TERMINATOR = 1;
    private const uint MAGIC = 0xcc93a4f5, TABLE_MAGIC = 0x46535400;
    private const string PARTITION = "GM-example", EXPECTED_PATH = "/a";
    private static readonly byte[] BASENAME = "a"u8.ToArray();

    [TestMethod]
    public void ReadsTheTableFromTheSectorDeclaredByTheVolume()
    {
        using var image = _Volume(out var key);
        var part = new WudPartition(PARTITION, VOLUME_START);
        Assert.AreEqual(EXPECTED_PATH, part.ReadFileTable(image, image.Length, key).Files.Single().Path);
    }

    [TestMethod]
    public void RejectsAPartitionBoundaryInsideTheTableAndAMismatchedKey()
    {
        using var image = _Volume(out var key);
        var part = new WudPartition(PARTITION, VOLUME_START);
        Assert.ThrowsExactly<InvalidDataException>(() => part.ReadFileTable(image, VOLUME_START + TABLE_SECTOR * SECTOR, key));
        key[FIRST] = byte.MaxValue;
        Assert.ThrowsExactly<InvalidDataException>(() => part.ReadFileTable(image, image.Length, key));
    }

    [TestMethod]
    public void CipherPaddingCannotTerminateAnUnterminatedFileName()
    {
        using var image = _Volume(out var key, includeTerminator: false);
        var part = new WudPartition(PARTITION, VOLUME_START);
        Assert.ThrowsExactly<InvalidDataException>(() => part.ReadFileTable(image, image.Length, key));
    }

    private static MemoryStream _Volume(out byte[] key, bool includeTerminator = true)
    {
        var image = new byte[IMAGE_SECTORS * SECTOR];
        var header = image.AsSpan(VOLUME_START);
        var length = NAME + BASENAME.Length + (includeTerminator ? TERMINATOR : FIRST);
        BinaryPrimitives.WriteUInt32BigEndian(header, MAGIC);
        BinaryPrimitives.WriteInt32BigEndian(header[SECTOR_FIELD..], SECTOR);
        BinaryPrimitives.WriteInt32BigEndian(header[SIZE_FIELD..], length);
        BinaryPrimitives.WriteInt32BigEndian(header[LOCATION_FIELD..], TABLE_SECTOR);
        var table = new byte[length];
        BinaryPrimitives.WriteUInt32BigEndian(table, TABLE_MAGIC);
        BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(SECTION_COUNT), ONE_SECTION);
        table[ROOT] = DIRECTORY;
        BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(ROOT + COUNT_FIELD), TOTAL_ENTRIES);
        BASENAME.CopyTo(table, NAME);
        key = new byte[KEY_BYTES];
        using var aes = Aes.Create();
        aes.SetKey(key);
        aes.EncryptCbc(table, new byte[KEY_BYTES], PaddingMode.Zeros).CopyTo(image, VOLUME_START + TABLE_SECTOR * SECTOR);
        return new(image, writable: false);
    }
}
