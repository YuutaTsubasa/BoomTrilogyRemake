using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldHintTagChecks
{
    private const string TABLE = "00D43E2A5B000000000200000008000C000000000000000000000000008DD6C77EE78BB66300000000";
    private const int MESSAGE_OFFSET = 39, MESSAGE_KEY = 33, KIND = 1, NAME_BYTES = 64, PADDING = 4;
    private const string TITLE = "SAMPLE_TITLE", TIP = "SAMPLE_TIP", PADDED_TIP = TIP + "\0padding";
    private const char LETTER = 'A';

    [TestMethod]
    public void ReadsEachTokenWithinItsOwnFieldAndStopsAtTheFirstNull()
    {
        var tag = _Tag(TITLE, PADDED_TIP);
        Assert.AreEqual((TITLE, TIP), HandheldStageTag.ReadHintKeys(tag));
        var unrelated = (byte[])tag.Clone();
        unrelated[KIND] = byte.MaxValue;
        Assert.IsNull(HandheldStageTag.ReadHintKeys(unrelated));
        tag[MESSAGE_KEY] = byte.MaxValue;
        Assert.IsNull(HandheldStageTag.ReadHintKeys(tag));
    }

    [TestMethod]
    public void CapsAnUnterminatedTokenAtTheNativeNameWidth()
    {
        var tag = _Tag(new string(LETTER, NAME_BYTES + PADDING), TIP);
        Assert.AreEqual((new string(LETTER, NAME_BYTES), TIP), HandheldStageTag.ReadHintKeys(tag));
    }

    private static byte[] _Tag(string header, string message)
    {
        var table = Convert.FromHexString(TABLE);
        table[MESSAGE_OFFSET] = checked((byte)header.Length);
        return [.. table, .. Encoding.ASCII.GetBytes(header), .. Encoding.ASCII.GetBytes(message)];
    }
}
