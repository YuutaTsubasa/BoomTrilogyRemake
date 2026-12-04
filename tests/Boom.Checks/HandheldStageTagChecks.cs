using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldStageTagChecks
{
    private const string TAG = "0056FAF9BB000000000200000008000C0000000000000000000000000042679AB229B72DB3040000000200000007000000";
    private const int TYPE_VALUE = 41, DAMAGE_OFFSET = 37, VALUES = 15, COUNT = 9, HEADER = 29, LAST_BYTE = 1, START = 0;
    private const uint DAMAGE = 0xbbf9fa56, VALUE = 0xb29a6742, OTHER = 0xc1a55, SEVEN = 7;
    private const byte OTHER_DAMAGE = 1, SHORT_FIELD = 2, OVERLAPS_KEYS = 3;

    [TestMethod]
    public void ReadsValuesInOffsetOrderAndIdentifiesWater()
    {
        var tag = Convert.FromHexString(TAG);
        Assert.IsTrue(HandheldStageTag.IsDamageWater(tag));
        Assert.AreEqual(SEVEN, HandheldStageTag.ReadUInt32(tag, DAMAGE, VALUE));
        tag[TYPE_VALUE] = OTHER_DAMAGE;
        Assert.IsFalse(HandheldStageTag.IsDamageWater(tag));
        Assert.IsNull(HandheldStageTag.ReadUInt32(tag, OTHER, VALUE));
        Assert.IsNull(HandheldStageTag.ReadUInt32(tag, DAMAGE, OTHER));
    }

    [TestMethod]
    public void RejectsOverlappingOrTruncatedTables()
    {
        var tag = Convert.FromHexString(TAG);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldStageTag.IsDamageWater(tag.AsMemory(START, HEADER - LAST_BYTE)));
        tag[VALUES] = OVERLAPS_KEYS;
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldStageTag.IsDamageWater(tag));
        tag = Convert.FromHexString(TAG);
        tag[COUNT] = byte.MaxValue;
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldStageTag.IsDamageWater(tag));
    }

    [TestMethod]
    public void RejectsWordsCrossingTheNextValueOrTheEnd()
    {
        var tag = Convert.FromHexString(TAG);
        tag[DAMAGE_OFFSET] = SHORT_FIELD;
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldStageTag.IsDamageWater(tag));
        tag = Convert.FromHexString(TAG);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldStageTag.ReadUInt32(tag.AsMemory(START, tag.Length - LAST_BYTE), DAMAGE, VALUE));
    }
}
