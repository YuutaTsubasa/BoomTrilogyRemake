using System.Buffers.Binary;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CryModelChunkChecks
{
    private const string MODEL = "43727954656B0000000000000000000014000000"
        + "02000000"
        + "0B00CCCC31080000400000002A0000001E000000"
        + "0000CCCC000000005E0000000700000010000000"
        + "00000000000000000000000000000000"
        + "FFFFFFFE3FC00000FEDC41005859"
        + "00000000000000000000000000000000";
    private const int INT_AT = 0, FLOAT_AT = sizeof(int);
    private const int TABLE_POINTER = 16, COUNT = 20, OFFSET = 32, LENGTH = 40, SECOND_ID = 56;
    private const int NODE_ID = 42, MESH_ID = 7, SHORT_AT = 8, TEXT_AT = 10, TEXT_LENGTH = 4;
    private const int NEGATIVE = -1, OVERLAP = 63, TOO_SHORT = 15, EXPECTED_INT = -2, EXPECTED_SHORT = 0xFEDC;
    private const uint NODE = 0xCCCC000B;
    private const int NODE_VERSION = 0x0831, MESH_VERSION = 0;
    private const float EXPECTED_FLOAT = 1.5f;
    private const string NAME = "A", SUFFIX = "XY";
    private const int SUFFIX_AT = 12, SUFFIX_LENGTH = 2;

    [TestMethod]
    public void ReadsLittleEndianDirectoryAndBigEndianChunkPayloads()
    {
        var model = CryModelChunks.Read(Convert.FromHexString(MODEL));
        var node = model[NODE_ID];
        Assert.AreEqual(NODE, node.Type);
        Assert.AreEqual(NODE_VERSION, node.Version);
        Assert.AreEqual(MESH_VERSION, model[MESH_ID].Version);
        Assert.AreEqual(EXPECTED_INT, node.Int(INT_AT));
        Assert.AreEqual(EXPECTED_FLOAT, node.Float(FLOAT_AT));
        Assert.AreEqual(EXPECTED_SHORT, node.UInt16(SHORT_AT));
        Assert.AreEqual(NAME, node.Text(TEXT_AT, TEXT_LENGTH));
        Assert.AreEqual(SUFFIX, node.Text(SUFFIX_AT, SUFFIX_LENGTH));
        Assert.IsTrue(model[MESH_ID].Data.IsEmpty);
    }

    [TestMethod]
    [DataRow(TABLE_POINTER, int.MaxValue)]
    [DataRow(COUNT, NEGATIVE)]
    [DataRow(COUNT, int.MaxValue)]
    [DataRow(OFFSET, OVERLAP)]
    [DataRow(OFFSET, int.MaxValue)]
    [DataRow(LENGTH, TOO_SHORT)]
    [DataRow(LENGTH, int.MaxValue)]
    [DataRow(SECOND_ID, NODE_ID)]
    public void RejectsInvalidDirectories(int field, int value)
    {
        var model = Convert.FromHexString(MODEL);
        BinaryPrimitives.WriteInt32LittleEndian(model.AsSpan(field), value);
        Assert.ThrowsExactly<InvalidDataException>(() => CryModelChunks.Read(model));
    }
}
