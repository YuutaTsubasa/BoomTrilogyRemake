using System.Buffers.Binary;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class Afs2BankChecks
{
    private sealed class LargeBank(byte[] table, long length) : MemoryStream(table)
    {
        public override long Length => length;
    }
    private const int START = 0, ONE = 1, TWO = 2, FOUR = 4, EIGHT = 8, OFFSET_WIDTH = 5, ID_WIDTH = 6;
    private const int COUNT = 8, ALIGNMENT = 12, IDS = 16, SECOND_ID = 18, OFFSETS = 20, FIRST_ID = 35, OTHER_ID = 9;
    private const int FIRST = 32, FIRST_END = 37, SECOND = 40, END = 44;
    private const long FAR = (long)int.MaxValue + ONE;
    private static readonly byte[] MAGIC = "AFS2"u8.ToArray();

    [TestMethod]
    public void FindsIdsInBankOrderAndSkipsAlignmentBetweenTracks()
    {
        using var stream = new MemoryStream(_Bank());
        var index = Afs2Bank.Read(stream);
        Assert.AreEqual(new Afs2Track(FIRST_ID, FIRST, FIRST_END - FIRST), index.Tracks[START]);
        Assert.AreEqual(new Afs2Track(OTHER_ID, SECOND, END - SECOND), index.Find(OTHER_ID));
        Assert.ThrowsExactly<InvalidDataException>(() => index.Find(ONE));
    }

    [TestMethod]
    public void ReadsLongOffsetsWithoutReadingTheAudio()
    {
        var data = _Bank();
        data[OFFSET_WIDTH] = EIGHT;
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(OFFSETS), FAR);
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(OFFSETS + EIGHT), FAR + FIRST_END);
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(OFFSETS + EIGHT + EIGHT), FAR + END);
        using var stream = new LargeBank(data, FAR + END);
        var index = Afs2Bank.Read(stream);
        Assert.AreEqual(new Afs2Track(OTHER_ID, FAR + SECOND, END - SECOND), index.Find(OTHER_ID));
        Assert.AreEqual(OFFSETS + EIGHT + EIGHT + EIGHT, stream.Position);
    }

    [TestMethod]
    [DataRow(OFFSET_WIDTH, 3)]
    [DataRow(ID_WIDTH, 8)]
    [DataRow(ALIGNMENT, 0)]
    [DataRow(OFFSETS, 4)]
    [DataRow(OFFSETS + FOUR, 30)]
    [DataRow(OFFSETS + FOUR + FOUR, 255)]
    [DataRow(SECOND_ID, FIRST_ID)]
    public void RejectsInvalidExtentsWidthsAndIds(int offset, int value)
    {
        var data = _Bank();
        data[offset] = (byte)value;
        using var stream = new MemoryStream(data);
        Assert.ThrowsExactly<InvalidDataException>(() => Afs2Bank.Read(stream));
    }

    private static byte[] _Bank()
    {
        var data = new byte[END];
        MAGIC.CopyTo(data, START);
        data[OFFSET_WIDTH] = FOUR;
        data[ID_WIDTH] = TWO;
        data[COUNT] = TWO;
        data[ALIGNMENT] = EIGHT;
        data[IDS] = FIRST_ID;
        data[SECOND_ID] = OTHER_ID;
        data[OFFSETS] = FIRST;
        data[OFFSETS + FOUR] = FIRST_END;
        data[OFFSETS + FOUR + FOUR] = END;
        return data;
    }
}
