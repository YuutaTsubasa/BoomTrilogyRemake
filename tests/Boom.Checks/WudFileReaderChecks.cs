using System.Diagnostics.CodeAnalysis;
using System.Buffers.Binary;
using System.Security.Cryptography;
using Boom.Remake.Assets.WiiU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed partial class WudFileReaderChecks
{
    private const int SECTOR = 0x8000, DATA_SECTOR = 2, DATA_SECTORS = 5, BLOCK = 16, RAW_STREAM = 1;
    private const int FIRST = 0, ONE = 1, INDEX = 1, AFTER_CHAIN = 23, TEST_LENGTH = 140003;
    private const int SEED = 43, AFTER_END = DATA_SECTORS * SECTOR - 2, MISSING_SECTION = 0;
    private const string PATH = "/item", UNKNOWN = "/missing", VOLUME = "GM-example";
    private static readonly byte[] KEY = new byte[BLOCK];
    private static readonly byte[] NAME = "item\0"u8.ToArray();

    [TestMethod]
    [DataRow(FIRST)]
    [DataRow(AFTER_CHAIN)]
    public void ExtractsOnlyTheFileBytesAcrossCipherChunks(int offset)
    {
        var plain = new byte[DATA_SECTORS * SECTOR];
        new Random(SEED).NextBytes(plain);
        var iv = new byte[BLOCK];
        BinaryPrimitives.WriteUInt16BigEndian(iv, INDEX);
        using var aes = Aes.Create();
        aes.SetKey(KEY);
        using var image = Image(aes.EncryptCbc(plain, iv, PaddingMode.None), offset, TEST_LENGTH, DATA_SECTORS);
        using var reader = new WudFileReader(image, new(VOLUME, FIRST), image.Length, KEY);
        using var output = new MemoryStream();
        reader.CopyTo(PATH, output);
        CollectionAssert.AreEqual(plain.AsSpan(offset, TEST_LENGTH).ToArray(), output.ToArray());
        CollectionAssert.AreEqual(output.ToArray(), reader.Read(PATH).ToArray());
    }

    [TestMethod]
    [DataRow(AFTER_END, TEST_LENGTH, DATA_SECTORS)]
    [DataRow(FIRST, ONE, MISSING_SECTION)]
    [DataRow(FIRST, ONE, DATA_SECTORS)]
    public void DeclaredRangeMustFitLogicalAndPhysicalBounds(int offset, int length, int sectors)
    {
        using var image = Image([], offset, length, sectors);
        using var reader = new WudFileReader(image, new(VOLUME, FIRST), image.Length, KEY);
        using var output = new MemoryStream();
        Assert.ThrowsExactly<InvalidDataException>(() => reader.CopyTo(PATH, output));
        Assert.AreEqual((long)FIRST, output.Length);
    }

    [TestMethod]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP016", Justification = "The check disposes early on purpose to test what happens after Dispose.")]
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP017", Justification = "The check disposes early on purpose to test what happens after Dispose.")]
    public void EmptyFilesAreReadableAndMissingFilesDoNotCreateOutput()
    {
        using var image = Image([], FIRST, FIRST, FIRST);
        using var reader = new WudFileReader(image, new(VOLUME, FIRST), image.Length, KEY);
        using var output = new MemoryStream();
        reader.CopyTo(PATH, output);
        CollectionAssert.AreEqual(output.ToArray(), reader.Read(PATH).ToArray());
        Assert.ThrowsExactly<FileNotFoundException>(() => reader.Read(UNKNOWN));
        Assert.ThrowsExactly<FileNotFoundException>(() => reader.CopyTo(UNKNOWN, output));
        reader.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => reader.CopyTo(PATH, output));
        Assert.ThrowsExactly<ObjectDisposedException>(() => reader.Read(PATH));
        Assert.IsTrue(image.CanRead);
        Assert.AreEqual((long)FIRST, output.Length);
    }

    internal static MemoryStream Image(byte[] payload, int offset, int length, int sectors, byte mode = RAW_STREAM, byte[]? key = null, byte[]? name = null)
    {
        const uint VOLUME_MAGIC = 0xcc93a4f5, TABLE_MAGIC = 0x46535400;
        const int SECTOR_SIZE = 4, SIZE = 0x14, LOCATION = 0x18, SECTION_COUNT = 8, HEADER = 32;
        const int SECTION_BYTES = 32, SECTIONS = 2, MODE = 0x14, ENTRY_BYTES = 16, ENTRIES = 2, ENTRY_SIZE = 8;
        const int SECTION_FIELD = 14, OFFSET = 4, SECTION_LENGTH = 4, FACTOR = 4;
        const int ROOT = HEADER + SECTIONS * SECTION_BYTES, FILE = ROOT + ENTRY_BYTES, NAMES = FILE + ENTRY_BYTES;
        var basename = name ?? NAME;
        var table = new byte[NAMES + basename.Length];
        BinaryPrimitives.WriteUInt32BigEndian(table, TABLE_MAGIC);
        Put(table, FACTOR, ONE);
        Put(table, SECTION_COUNT, SECTIONS);
        var section = HEADER + INDEX * SECTION_BYTES;
        Put(table, section, DATA_SECTOR);
        Put(table, section + SECTION_LENGTH, sectors);
        table[section + MODE] = mode;
        table[ROOT] = ONE;
        Put(table, ROOT + ENTRY_SIZE, ENTRIES);
        Put(table, FILE + OFFSET, offset);
        Put(table, FILE + ENTRY_SIZE, length);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(FILE + SECTION_FIELD), INDEX);
        basename.CopyTo(table, NAMES);
        var image = new byte[DATA_SECTOR * SECTOR + payload.Length];
        BinaryPrimitives.WriteUInt32BigEndian(image, VOLUME_MAGIC);
        Put(image, SECTOR_SIZE, SECTOR);
        Put(image, SIZE, table.Length);
        Put(image, LOCATION, ONE);
        using var aes = Aes.Create();
        aes.SetKey(key ?? KEY);
        aes.EncryptCbc(table, new byte[BLOCK], PaddingMode.Zeros).CopyTo(image, SECTOR);
        payload.CopyTo(image, DATA_SECTOR * SECTOR);
        return new(image, writable: false);

        static void Put(byte[] bytes, int at, int value) => BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(at), value);
    }
}
