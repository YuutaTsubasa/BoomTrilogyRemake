using Boom.Remake.Assets.WiiU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CryPayloadChecks
{
    private const string NAME = "example";
    private const int ZERO = 0, ONE = 1, TWO = 2, THREE = 3, MANY = 130, LITERAL = 128, MATCH_THREE = 64, MATCH_SIX = 67;
    private const byte FIRST = 65, SECOND = 66;

    [TestMethod]
    public void CopiesOverlappingMatchesAndReturnsRawStorageUnmodified()
    {
        byte[] expected = [FIRST, SECOND, FIRST, SECOND, FIRST, SECOND, FIRST, SECOND];
        CollectionAssert.AreEqual(expected, _Decode(expected.Length, TWO, FIRST, SECOND, MATCH_SIX, TWO));
        var raw = new CryArchiveEntry(NAME, ZERO, expected.Length, false, expected);
        Assert.AreEqual(raw.Stored, raw.Decode());
    }

    [TestMethod]
    public void ReadsMultiByteLiteralLengthAndMatchDistance()
    {
        var literal = Enumerable.Range(ZERO, MANY).Select(index => (byte)index).ToArray();
        const byte HIGH_DIGIT = 129;
        byte[] encoded = [HIGH_DIGIT, TWO, .. literal, MATCH_THREE, HIGH_DIGIT, TWO];
        byte[] expected = [.. literal, .. literal[..THREE]];
        CollectionAssert.AreEqual(expected, _Decode(expected.Length, encoded));
    }

    [TestMethod]
    public void RejectsIncompleteOrOutOfRangeCommands()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => _Decode(THREE, MATCH_THREE, ONE));
        Assert.ThrowsExactly<InvalidDataException>(() => _Decode(ONE + THREE, ONE, FIRST, MATCH_THREE, ZERO));
        Assert.ThrowsExactly<InvalidDataException>(() => _Decode(TWO, TWO, FIRST));
        Assert.ThrowsExactly<InvalidDataException>(() => _Decode(ONE, LITERAL));
        Assert.ThrowsExactly<InvalidDataException>(() => _Decode(ONE, ONE, FIRST, MATCH_THREE));
        Assert.ThrowsExactly<InvalidDataException>(() => _Decode(TWO, ONE, FIRST));
        Assert.ThrowsExactly<InvalidDataException>(() => _Decode(int.MaxValue, ONE, FIRST));
        Assert.ThrowsExactly<InvalidDataException>(() => _Decode(ONE, byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue, ONE));
    }

    private static byte[] _Decode(int size, params byte[] packed) =>
        new CryArchiveEntry(NAME, ZERO, size, true, packed).Decode().ToArray();
}
