using System.Buffers.Binary;
using Boom.Remake.Assets.WiiU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class WudFileTableChecks
{
    private const int HEADER = 32, SECTION = 32, ENTRY = 16, ENTRIES = HEADER + SECTION, COUNT = 6;
    private const int SIZE_FIELD = 8, FLAG_FIELD = 12, SECTION_FIELD = 14, NAME_BYTE = 3;
    private const int FIRST = 0, ONE = 1, TWO = 2, THREE = 3, FOUR = 4, FIVE = 5;
    private const int FACTOR = 32, DIRECT = 4, FILE = 0, DIR = 1, SECTOR = 32768;
    private const int RAW_NAME = 15, ROOT_FILE_NAME = 19, TOP_NAME = 1, INNER_NAME = 5, MESH_NAME = 11;
    private const string MESH_PATH = "/top/inner/map", RAW_PATH = "/top/raw", ROOT_FILE = "/end";
    private static readonly byte[] NAMES = "\0top\0inner\0map\0raw\0end\0"u8.ToArray();
    private static readonly byte[] SIGNATURE = "FST\0"u8.ToArray();

    [TestMethod]
    public void RestoresEnclosingDirectoryAndDistinguishesScaledAndByteOffsets()
    {
        var table = WudFileTable.Parse(_Data());
        Assert.AreEqual(new WudSection(SECTOR, SECTOR * TWO, FIRST, FIRST), table.Sections.Single());
        CollectionAssert.AreEqual(new[]
        {
            new WudFile(MESH_PATH, FACTOR * THREE, ONE, FIRST, FIRST),
            new WudFile(RAW_PATH, THREE, TWO, FIRST, DIRECT),
            new WudFile(ROOT_FILE, FIRST, FIRST, FIRST, FIRST)
        }, table.Files.ToArray());
    }

    [TestMethod]
    public void NestedDirectoriesCanEndAtTheSameEntry()
    {
        var data = _Data();
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(ENTRIES + TWO * ENTRY + SIZE_FIELD), FIVE);
        var files = WudFileTable.Parse(data).Files;
        const string NESTED_RAW = "/top/inner/raw";
        Assert.AreEqual(NESTED_RAW, files[ONE].Path);
        Assert.AreEqual(ROOT_FILE, files[TWO].Path);
    }

    [TestMethod]
    [DataRow(ENTRIES + ENTRY * TWO + SIZE_FIELD + THREE, COUNT)]
    [DataRow(ENTRIES + ENTRY * THREE + NAME_BYTE, byte.MaxValue)]
    [DataRow(ENTRIES + ENTRY * THREE + SECTION_FIELD + ONE, ONE)]
    [DataRow(ENTRIES + ENTRY * TWO + FOUR + THREE, FIRST)]
    public void RejectsMalformedSubtreesNamesAndSectionReferences(int index, int value)
    {
        var data = _Data();
        data[index] = checked((byte)value);
        Assert.ThrowsExactly<InvalidDataException>(() => WudFileTable.Parse(data));
    }

    private static byte[] _Data()
    {
        var data = new byte[ENTRIES + COUNT * ENTRY + NAMES.Length];
        SIGNATURE.CopyTo(data, FIRST);
        Write(FOUR, FACTOR);
        Write(SIZE_FIELD, ONE);
        Write(HEADER, ONE);
        Write(HEADER + FOUR, TWO);
        Node(FIRST, DIR, FIRST, FIRST, COUNT);
        Node(ONE, DIR, TOP_NAME, FIRST, FIVE);
        Node(TWO, DIR, INNER_NAME, ONE, FOUR);
        Node(THREE, FILE, MESH_NAME, THREE, ONE);
        Node(FOUR, FILE, RAW_NAME, THREE, TWO, DIRECT);
        Node(FIVE, FILE, ROOT_FILE_NAME, FIRST, FIRST);
        NAMES.CopyTo(data, ENTRIES + COUNT * ENTRY);
        return data;

        void Write(int at, int value) => BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(at), value);
        void Node(int index, byte type, byte name, int offset, int size, ushort flags = FIRST)
        {
            var at = ENTRIES + index * ENTRY;
            data[at] = type;
            data[at + NAME_BYTE] = name;
            Write(at + FOUR, offset);
            Write(at + SIZE_FIELD, size);
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(at + FLAG_FIELD), flags);
        }
    }
}
