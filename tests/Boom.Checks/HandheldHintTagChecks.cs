using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldHintTagChecks
{
    private const string TABLE = "00D43E2A5B000000000200000008000C000000000000000000000000008DD6C77EE78BB66300000000";
    private const int MESSAGE_OFFSET = 39, MESSAGE_KEY = 33, KIND = 1, NAME_BYTES = 64, PADDING = 4;

    [TestMethod]
    public void ReadsEachTokenWithinItsOwnFieldAndStopsAtTheFirstNull()
    {
        var tag = _Tag("SAMPLE_TITLE"u8.ToArray(), "SAMPLE_TIP\0padding"u8.ToArray());
        Assert.AreEqual(("SAMPLE_TITLE", "SAMPLE_TIP"), HandheldStageTag.ReadHintKeys(tag));
        var unrelated = (byte[])tag.Clone();
        unrelated[KIND] = byte.MaxValue;
        Assert.IsNull(HandheldStageTag.ReadHintKeys(unrelated));
        tag[MESSAGE_KEY] = byte.MaxValue;
        Assert.IsNull(HandheldStageTag.ReadHintKeys(tag));
    }

    [TestMethod]
    public void CapsAnUnterminatedTokenAtTheNativeNameWidth()
    {
        var header = Enumerable.Repeat((byte)'A', NAME_BYTES + PADDING).ToArray();
        var tag = _Tag(header, "SAMPLE_TIP"u8.ToArray());
        Assert.AreEqual((new string('A', NAME_BYTES), "SAMPLE_TIP"), HandheldStageTag.ReadHintKeys(tag));
    }

    private static byte[] _Tag(byte[] header, byte[] message)
    {
        var table = Convert.FromHexString(TABLE);
        table[MESSAGE_OFFSET] = checked((byte)header.Length);
        return [.. table, .. header, .. message];
    }
}
