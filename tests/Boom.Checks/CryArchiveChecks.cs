using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Assets.WiiU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CryArchiveChecks
{
    private const int START = 0, ONE = 1, TWO = 2, THREE = 3, HEADER = 16, EXPANDED = 4, VARIANT = 12;
    private const int DEFAULT_VARIANT = -1, PLATFORM = 5;
    private const char ARCHIVE_SEPARATOR = '/';
    private const string ALL_FILES = "*";
    private const string UPPER_NAME = "Example", LOWER_NAME = "example", EMPTY_NAME = "Empty";
    private static readonly byte[] SIGNATURE = "strm"u8.ToArray();
    private static readonly byte[] PAYLOAD = [TWO, THREE];

    [TestMethod]
    public void KeepsPayloadBoundariesAndPrefersTheDefaultVariantByName()
    {
        var first = EntryFixture(UPPER_NAME, TWO, THREE, PLATFORM);
        var next = EntryFixture(LOWER_NAME, START, TWO, DEFAULT_VARIANT);
        var empty = EntryFixture(EMPTY_NAME, START, START, PLATFORM, []);
        byte[] archive = [.. SIGNATURE, .. first, .. next, .. empty];
        var entries = CryArchive.Read(archive);
        Assert.AreEqual(THREE, entries.Count);
        Assert.IsTrue(entries[START].Compressed);
        Assert.AreEqual(THREE, entries[START].ExpandedLength);
        CollectionAssert.AreEqual(PAYLOAD, entries[START].Stored.ToArray());
        Assert.IsFalse(entries[ONE].Compressed);
        Assert.AreEqual(DEFAULT_VARIANT, entries[ONE].Variant);
        Assert.IsTrue(entries[TWO].Stored.IsEmpty);
        CollectionAssert.AreEqual(new[] { entries[ONE], entries[TWO] }, CryArchive.DefaultAssets(entries).ToArray());
    }

    [TestMethod]
    public void AcceptsAnEmptyArchiveAndRejectsPartialRecords()
    {
        Assert.IsEmpty(CryArchive.Read(SIGNATURE));
        byte[] archive = [.. SIGNATURE, .. EntryFixture(UPPER_NAME, START, TWO, PLATFORM)];
        Enumerable.Range(SIGNATURE.Length + ONE, archive.Length - SIGNATURE.Length - ONE).ToList().ForEach(length =>
            Assert.ThrowsExactly<InvalidDataException>(() => CryArchive.Read(archive.AsMemory(START, length))));
        archive[START] = byte.MaxValue;
        Assert.ThrowsExactly<InvalidDataException>(() => CryArchive.Read(archive));
    }

    [TestMethod]
    [DataRow(-1, TWO)]
    [DataRow(START, -1)]
    [DataRow(THREE, TWO)]
    [DataRow(START, THREE)]
    public void RejectsNegativeAndOversizedLengths(int packed, int expanded)
    {
        byte[] archive = [.. SIGNATURE, .. EntryFixture(UPPER_NAME, packed, expanded, PLATFORM)];
        Assert.ThrowsExactly<InvalidDataException>(() => CryArchive.Read(archive));
    }

    internal static byte[] PackDirectory(string root) =>
        [..SIGNATURE, ..Directory.EnumerateFiles(root, ALL_FILES, SearchOption.AllDirectories).SelectMany(file =>
        {
            var bytes = File.ReadAllBytes(file);
            return EntryFixture(Path.GetRelativePath(root, file).Replace(Path.DirectorySeparatorChar, ARCHIVE_SEPARATOR), START, bytes.Length, DEFAULT_VARIANT, bytes);
        })];

    internal static byte[] EntryFixture(string name, int packed, int expanded, int variant, byte[]? payload = null)
    {
        var header = new byte[HEADER];
        BinaryPrimitives.WriteInt32BigEndian(header, packed);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(EXPANDED), expanded);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(VARIANT), variant);
        return [.. header, .. Encoding.UTF8.GetBytes(name), byte.MinValue, .. payload ?? PAYLOAD];
    }
}
