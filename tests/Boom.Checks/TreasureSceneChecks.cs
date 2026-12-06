using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Assets;
using Boom.Remake.Assets.Handheld;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class TreasureSceneChecks
{
    private const string WORLD = "ASWW", FORM = "FORM", PROFILE = "PROF", INSTANCE = "GINS", HEADER = "GINH", TAG = "TAG2";
    private const string FIRST = "FirstPod", SECOND = "SecondPod", UNUSED = "Template", HAMMER = "HammerItemPod", JUNK = "JunkItemPod";
    private const int SIZE = 4, BODY = 8, FLAGS = 50, NAME = 62, NAME_BYTES = 32, ZERO = 0, PLACED = 1;
    private const int CLASS = 1, COUNT = 9, OFFSETS = 13, VALUES = 15, TABLE = 29, VALUE_OFFSET = 6;
    private const uint ITEM_KIND = 0x04b6fb5b, PREFAB = 0x79f40122;

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ReadsPlacedPrefabsWithUnrelatedInstanceNamesAndIgnoresTemplates(bool standalone)
    {
        var data = _Scene([.. _Instance(FIRST, HAMMER, true), .. _Instance(SECOND, JUNK, true), .. _Instance(UNUSED, HAMMER, false)], standalone);
        using var stream = new MemoryStream(data);
        var found = AsanTreasureReader.Read(stream, data.Length);
        CollectionAssert.AreEquivalent(new[] { FIRST, SECOND }, found.Keys.ToArray());
        Assert.AreEqual(HAMMER, found[FIRST]);
        Assert.AreEqual(JUNK, found[SECOND]);
    }

    [TestMethod]
    public void RejectsConflictingPrefabsAndTruncatedAttributeValues()
    {
        var duplicate = _Scene([.. _Instance(FIRST, HAMMER, true), .. _Instance(FIRST, JUNK, true)]);
        using var first = new MemoryStream(duplicate);
        Assert.ThrowsExactly<InvalidDataException>(() => AsanTreasureReader.Read(first, duplicate.Length));
        var damaged = _Scene(_Instance(FIRST, HAMMER, true, ushort.MaxValue));
        using var second = new MemoryStream(damaged);
        Assert.ThrowsExactly<InvalidDataException>(() => AsanTreasureReader.Read(second, damaged.Length));
    }

    private static byte[] _Scene(byte[] instances, bool standalone = false)
    {
        var form = _Chunk(FORM, _Chunk(PROFILE, instances));
        return standalone ? form : _Chunk(WORLD, form);
    }

    private static byte[] _Instance(string name, string prefab, bool placed, ushort valueOffset = VALUE_OFFSET)
    {
        var header = new byte[NAME + NAME_BYTES];
        header[FLAGS] = placed ? (byte)PLACED : (byte)ZERO;
        Encoding.ASCII.GetBytes(name, header.AsSpan(NAME));
        var tag = new byte[TABLE + VALUE_OFFSET + SIZE];
        BinaryPrimitives.WriteUInt32LittleEndian(tag.AsSpan(CLASS), ITEM_KIND);
        BinaryPrimitives.WriteUInt32LittleEndian(tag.AsSpan(COUNT), PLACED);
        BinaryPrimitives.WriteUInt16LittleEndian(tag.AsSpan(OFFSETS), SIZE);
        BinaryPrimitives.WriteUInt16LittleEndian(tag.AsSpan(VALUES), valueOffset);
        BinaryPrimitives.WriteUInt32LittleEndian(tag.AsSpan(TABLE), PREFAB);
        BinaryPrimitives.WriteUInt32LittleEndian(tag.AsSpan(TABLE + VALUE_OFFSET), HandheldNameHash.Compute(prefab));
        return _Chunk(INSTANCE, [.. _Chunk(HEADER, header), .. _Chunk(TAG, tag)]);
    }

    private static byte[] _Chunk(string name, byte[] contents)
    {
        var bytes = new byte[BODY + contents.Length];
        Encoding.ASCII.GetBytes(name, bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(SIZE), SIZE + contents.Length);
        contents.CopyTo(bytes, BODY);
        return bytes;
    }
}
