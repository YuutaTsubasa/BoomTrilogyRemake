using System.Buffers.Binary;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldStringTableChecks
{
    public enum Field
    {
        Count = 20, Keys = 24, Offsets = 28, Text = 32, FirstKey = 36,
        FirstIndex = 40, SecondKey = 44, FirstOffset = 68
    }

    internal const string FIXTURE = "535354524e33445300000000000000000000000004000000240000004400000054000000"
        + "b2201704020000006b5ec804010000002d8df0030300000021635c0000000000"
        + "0000000006000000060000000d000000636166c3a900e4b896e7958c0000";
    private const string EMPTY_TABLE = "535354524e33445300000000000000000000000000000000240000002400000024000000";
    private const string ALIASES = "535354524e33445300000000000000000000000008000000240000006400000084000000"
        + "3eb9b70300000000f00d1f0001000000873b070402000000a4be230003000000e7fc1e00040000004cc7260005000000ec236b8f06000000e78bb66307000000"
        + "00000000060000000d00000013000000190000001f000000250000002d000000"
        + "2442657461002447616d6d6100726561647900244261636b00244c6f6f70002453656c660024416273656e740024416c7068612064657461696c7300";
    private const string HELLO = "$hello", TWINS = "$Twins", EMPTY = "$EMPTY", ECHO = "$écho";
    private const string WORLD = "世界", CAFE = "café", FALLBACK = "fallback";
    private const int COUNT = 4, NO_ENTRIES = 0, FIRST = 0, TEXT = 84, TRUNCATED = 35;
    private const byte INVALID_UTF8 = 0xff, UNTERMINATED = (byte)'A';
    private const int LAST = 1, HASH_SIZE = sizeof(uint);
    private static readonly byte[] ATTACHED_TEXT = "$Alpha確認\0"u8.ToArray();
    private const int MESSAGE_BYTES = 15;

    [TestMethod]
    public void ResolvesPermutedIndicesSharedStringsAndUtf8IndependentlyOfSourceBuffer()
    {
        var bytes = Convert.FromHexString(FIXTURE);
        var table = HandheldStringTable.Read(bytes);
        Array.Clear(bytes);
        Assert.AreEqual(COUNT, table.Count);
        Assert.AreEqual(WORLD, table.Resolve(HELLO, FALLBACK));
        Assert.AreEqual(WORLD, table.Resolve(TWINS, FALLBACK));
        Assert.AreEqual(CAFE, table.Resolve(ECHO, FALLBACK));
        Assert.AreEqual(string.Empty, table.Resolve(EMPTY, FALLBACK));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("$")]
    [DataRow("hello")]
    [DataRow("$missing")]
    public void MissingTokenUsesCallerFallback(string? token)
    {
        var table = HandheldStringTable.Read(Convert.FromHexString(FIXTURE));
        Assert.AreEqual(FALLBACK, table.Resolve(token, FALLBACK));
    }

    [TestMethod]
    public void EmptyTableContainsNoEntries()
    {
        var table = HandheldStringTable.Read(Convert.FromHexString(EMPTY_TABLE));
        Assert.AreEqual(NO_ENTRIES, table.Count);
        Assert.AreEqual(FALLBACK, table.Resolve(HELLO, FALLBACK));
    }

    [TestMethod]
    [DataRow("$Alpha", "ready")]
    [DataRow("$Gamma", "ready")]
    [DataRow("$Message", "$Alpha details")]
    [DataRow("$Loop", FALLBACK)]
    [DataRow("$Self", FALLBACK)]
    [DataRow("$Dangling", FALLBACK)]
    public void FollowsWholeTokenAliasesAndSafelyHandlesBrokenChains(string token, string expected)
    {
        var table = HandheldStringTable.Read(Convert.FromHexString(ALIASES));
        Assert.AreEqual(expected, table.Resolve(token, FALLBACK));
    }

    [TestMethod]
    public void PreservesAButtonTokenDirectlyFollowedByLocalizedText()
    {
        const string TOKEN = "$Message", EXPECTED = "$Alpha確認";
        var original = Convert.FromHexString(ALIASES);
        var joined = original[..^MESSAGE_BYTES].Concat(ATTACHED_TEXT).ToArray();
        Assert.AreEqual(EXPECTED, HandheldStringTable.Read(joined).Resolve(TOKEN, FALLBACK));
    }

    [TestMethod]
    [DataRow(Field.Count, -1)]
    [DataRow(Field.Count, int.MaxValue)]
    [DataRow(Field.Keys, 35)]
    [DataRow(Field.Keys, int.MaxValue)]
    [DataRow(Field.Offsets, 67)]
    [DataRow(Field.Text, 83)]
    [DataRow(Field.Text, int.MaxValue)]
    [DataRow(Field.FirstIndex, -1)]
    [DataRow(Field.FirstIndex, 4)]
    [DataRow(Field.FirstOffset, -1)]
    [DataRow(Field.FirstOffset, int.MaxValue)]
    [DataRow(Field.FirstOffset, 1)]
    public void InvalidSectionsIndicesAndStringStartsFail(Field field, int value)
    {
        var bytes = Convert.FromHexString(FIXTURE);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan((int)field), value);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldStringTable.Read(bytes));
    }

    [TestMethod]
    public void TruncationDuplicateKeysAndMalformedTextFail()
    {
        var bytes = Convert.FromHexString(FIXTURE);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldStringTable.Read(bytes.AsMemory(FIRST, TRUNCATED)));
        var withoutTerminator = Convert.FromHexString(FIXTURE);
        withoutTerminator[^LAST] = UNTERMINATED;
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldStringTable.Read(withoutTerminator));
        bytes[TEXT] = INVALID_UTF8;
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldStringTable.Read(bytes));
        bytes = Convert.FromHexString(FIXTURE);
        bytes.AsSpan((int)Field.FirstKey, HASH_SIZE).CopyTo(bytes.AsSpan((int)Field.SecondKey));
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldStringTable.Read(bytes));
        bytes = Convert.FromHexString(FIXTURE);
        bytes[FIRST] = INVALID_UTF8;
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldStringTable.Read(bytes));
    }
}
