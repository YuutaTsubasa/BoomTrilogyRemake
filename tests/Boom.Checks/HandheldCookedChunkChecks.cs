using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldCookedChunkChecks
{
    private const int TAG = 4, SIZE = sizeof(int), HEADER = TAG + SIZE;
    private const int FIRST = 0, SECOND = 1, MISSING_BYTE = 1;
    private const string MODEL = "MESH", LIGHT = "LITB", PROFILE = "PROF", FORM = "FORM";
    private const string ASSET_WRAPPER = "ASAN", DATABASE = "ASDB", WORLD_WRAPPER = "ASWW", METADATA = "NOTE";
    private static readonly byte[] VALUE = [0x24, 0x81];

    [TestMethod]
    public void ResolvesWorldAndAssetContainersWithOrWithoutOuterWrappers()
    {
        var mesh = _Put(MODEL, VALUE);
        var light = _Put(LIGHT, []);
        var form = _Put(FORM, [.. _Put(PROFILE, mesh), .. _Put(METADATA, []), .. _Put(PROFILE, light)]);
        byte[] joined = [.. _Put(ASSET_WRAPPER, _Put(DATABASE, mesh)), .. _Put(WORLD_WRAPPER, form)];
        string[] tags = [MODEL, LIGHT];
        CollectionAssert.AreEqual(tags, HandheldCookedChunk.World(joined).Select(c => c.Tag).ToArray());
        CollectionAssert.AreEqual(tags, HandheldCookedChunk.World(form).Select(c => c.Tag).ToArray());
        CollectionAssert.AreEqual(tags, HandheldCookedChunk.Assets(form).Select(c => c.Tag).ToArray());
        var asset = HandheldCookedChunk.Assets(joined).Single();
        Assert.AreEqual(MODEL, asset.Tag);
        CollectionAssert.AreEqual(VALUE, asset.Payload.ToArray());
    }

    [TestMethod]
    public void ReadsNestedSiblingsIndependentlyAcrossRepeatedAndInterleavedPasses()
    {
        var outer = _Put(FORM, [.. _Put(MODEL, VALUE), .. _Put(LIGHT, [])]);
        var children = HandheldCookedChunk.Children(outer).Single().Children();
        using var first = children.GetEnumerator();
        using var second = children.GetEnumerator();
        Assert.IsTrue(first.MoveNext());
        Assert.IsTrue(first.MoveNext());
        Assert.IsTrue(second.MoveNext());
        Assert.AreEqual(LIGHT, first.Current.Tag);
        Assert.AreEqual(MODEL, second.Current.Tag);
        Assert.IsTrue(second.MoveNext());
        Assert.IsTrue(second.Current.Payload.IsEmpty);
        Assert.IsFalse(first.MoveNext());
        Assert.IsFalse(second.MoveNext());
        var again = children.ToArray();
        Assert.AreEqual(MODEL, again[FIRST].Tag);
        Assert.AreEqual(LIGHT, again[SECOND].Tag);
    }

    [TestMethod]
    public void RejectsTruncatedHeadersAndOutOfParentPayloadsWhenReached()
    {
        byte[] tail = [.. _Put(MODEL, VALUE), .. new byte[HEADER - MISSING_BYTE]];
        var chunks = HandheldCookedChunk.Children(tail);
        Assert.AreEqual(MODEL, chunks.First().Tag);
        Assert.ThrowsExactly<InvalidDataException>(() => chunks.ToArray());
        var nested = _Put(LIGHT, []);
        BinaryPrimitives.WriteInt32LittleEndian(nested.AsSpan(TAG), int.MaxValue);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldCookedChunk.Children(_Put(FORM, nested)).Single().Children().ToArray());
        BinaryPrimitives.WriteInt32LittleEndian(nested.AsSpan(TAG), SIZE - MISSING_BYTE);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldCookedChunk.Children(nested).ToArray());
        Assert.IsFalse(HandheldCookedChunk.Children(ReadOnlyMemory<byte>.Empty).Any());
    }

    private static byte[] _Put(string tag, byte[] payload)
    {
        var bytes = new byte[HEADER + payload.Length];
        Encoding.ASCII.GetBytes(tag).CopyTo(bytes, FIRST);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(TAG), payload.Length + SIZE);
        payload.CopyTo(bytes, HEADER);
        return bytes;
    }
}
