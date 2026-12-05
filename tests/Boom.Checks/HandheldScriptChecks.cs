using System.Buffers.Binary;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldScriptChecks
{
    public enum Field
    {
        Version = 4, Platform = 8, Size = 12, RootCount = 16, FirstRoot = 20, SecondRoot = 24,
        RootParent = 36, Children = 44, Attributes = 48, ChildParent = 84, ChildPointer = 100,
        LabelPointer = 108, CountPointer = 116, TextHash = 136
    }

    private const string TREE = "584d4c42040000004e334453a4000000020000001c00000034000000e2782600"
        + "0000000000000000010002006400000068000000050e24000000000000000000"
        + "000001000000000078000000639b2500000000001c0000000000010000000000"
        + "800000004c000000d4864d0488000000ef58d50394000000309eb70388000000"
        + "9358ca8a9800000021721f00436166c3a9000000f9ffffff0000803f000000c0"
        + "0000003f";
    private const string EMPTY = "584d4c42040000004e3344531400000000000000";
    private const string ROOT = "ROOT", META = "META", PROP = "PROP", LABEL = "label", ALIAS = "Alias", COUNT = "COUNT", OFFSET = "Offset";
    private const string TEXT = "Café", ABSENT = "missing", BINARY = "f9ffffff";
    private const int ROOTS = 2, FIRST = 0, SECOND = 1, NEGATIVE = -7, Y = sizeof(float), Z = Y + Y;
    private const int SHORT_HEADER = 19, NO_ROOTS = 0, PADDED_SIZE = 168;
    private const float X_VALUE = 1f, Y_VALUE = -2f, Z_VALUE = 0.5f;
    private static readonly byte[] TAIL = [0x51, 0x52, 0x53];

    [TestMethod]
    public void ReadsBothRootsChildOrderSharedTextAndTypedValues()
    {
        var bytes = Convert.FromHexString(TREE);
        var roots = HandheldScriptReader.Read(bytes);
        Array.Clear(bytes);
        Assert.AreEqual(ROOTS, roots.Length);
        Assert.AreEqual(HandheldNameHash.Compute(ROOT), roots[FIRST].Kind);
        Assert.AreEqual(HandheldNameHash.Compute(META), roots[SECOND].Kind);
        var label = roots[FIRST].Attribute(LABEL)!.Value;
        Assert.AreEqual(TEXT, label.Text);
        Assert.AreEqual(label.Bytes, roots[SECOND].Attribute(ALIAS)!.Value.Bytes);
        var count = roots[FIRST].Attribute(COUNT)!.Value;
        Assert.IsNull(count.Text);
        Assert.AreEqual(NEGATIVE, count.ReadInt32());
        CollectionAssert.AreEqual(Convert.FromHexString(BINARY), count.Bytes.ToArray());
        Assert.IsNull(roots[FIRST].Attribute(ABSENT));
        var child = roots[FIRST].Descendants().Single();
        Assert.AreEqual(HandheldNameHash.Compute(PROP), child.Kind);
        Assert.IsEmpty(child.Children);
        var vector = child.Attribute(OFFSET)!.Value;
        Assert.AreEqual(X_VALUE, vector.ReadSingle());
        Assert.AreEqual(Y_VALUE, vector.ReadSingle(Y));
        Assert.AreEqual(Z_VALUE, vector.ReadSingle(Z));
    }

    [TestMethod]
    public void AcceptsEmptyTreeAndUnpaddedFinalValue()
    {
        Assert.AreEqual(NO_ROOTS, HandheldScriptReader.Read(Convert.FromHexString(EMPTY)).Length);
        var bytes = Convert.FromHexString(TREE).Concat(TAIL).ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan((int)Field.Size), PADDED_SIZE);
        var vector = HandheldScriptReader.Read(bytes)[FIRST].Children.Single().Attribute(OFFSET)!.Value;
        CollectionAssert.AreEqual(TAIL, vector.Bytes.AsSpan()[^TAIL.Length..].ToArray());
    }

    [TestMethod]
    public void PayloadWithUnmatchedHashStaysBinary()
    {
        var bytes = Convert.FromHexString(TREE);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan((int)Field.TextHash), FIRST);
        var label = HandheldScriptReader.Read(bytes)[FIRST].Attribute(LABEL)!.Value;
        Assert.IsNull(label.Text);
        Assert.IsFalse(label.Bytes.IsEmpty);
    }

    [TestMethod]
    public void MissingNumericComponentIsReportedAsInvalidAssetData()
    {
        const int SHORT_TAIL = 1, NEGATIVE_OFFSET = -1;
        var count = HandheldScriptReader.Read(Convert.FromHexString(TREE))[FIRST].Attribute(COUNT)!.Value;
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => count.ReadInt32(NEGATIVE_OFFSET));
        Assert.ThrowsExactly<InvalidDataException>(() => count.ReadInt32(SHORT_TAIL));
        Assert.ThrowsExactly<InvalidDataException>(() => count.ReadSingle(int.MaxValue));
    }

    [TestMethod]
    [DataRow(Field.Version, 3)]
    [DataRow(Field.Platform, 0)]
    [DataRow(Field.Size, 160)]
    [DataRow(Field.RootCount, -1)]
    [DataRow(Field.RootCount, int.MaxValue)]
    [DataRow(Field.FirstRoot, 20)]
    [DataRow(Field.FirstRoot, 27)]
    [DataRow(Field.FirstRoot, int.MaxValue)]
    [DataRow(Field.SecondRoot, 28)]
    [DataRow(Field.RootParent, 28)]
    [DataRow(Field.ChildParent, 0)]
    [DataRow(Field.Children, 104)]
    [DataRow(Field.Attributes, 160)]
    [DataRow(Field.ChildPointer, 28)]
    [DataRow(Field.LabelPointer, 84)]
    [DataRow(Field.LabelPointer, -4)]
    [DataRow(Field.CountPointer, 164)]
    public void RejectsInvalidHeaderOverlapsCyclesAndOutOfRangePointers(Field field, int value)
    {
        var bytes = Convert.FromHexString(TREE);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan((int)field), value);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldScriptReader.Read(bytes));
    }

    [TestMethod]
    public void TruncatedHeaderFailsBeforeReadingAnyFields()
    {
        var bytes = Convert.FromHexString(TREE);
        Assert.ThrowsExactly<InvalidDataException>(() => HandheldScriptReader.Read(bytes.AsMemory(FIRST, SHORT_HEADER)));
    }
}
