using System.Text;
using Boom.Remake.Assets.WiiU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LyricObjectiveIndexChecks
{
    private const int START = 0, ONE = 1, TABLE = 10, FIELD = 9, SET_GLOBAL = 7, LOAD = 1, RETURN = 30, CALL = 28;
    private const int A = 64, C = 16384, CONSTANT = 256, BANK = 24, TOTAL = BANK * 2, REGISTERS = 3, STRING = 4;
    private const uint B = 8388608;
    private const string GLOBAL = "BRBUserStats", UNIQUE = "Unique", KEY = "CritObj_Fixture", FIRST = "2 5 1 17 3 0 ", SECOND = "2 5 1 18 3 0 ";
    private static readonly byte[] HEADER = [0x1b, 0x4c, 0x75, 0x61, 0x51, 0, 1, 4, 4, 4, 4, 0];

    [TestMethod]
    public void ResolvesBothBanksFromAssignedPositions()
    {
        var index = LyricObjectiveIndex.Read(_Script());
        Assert.HasCount(TOTAL, index);
        Assert.AreEqual(ONE, index[KEY + TOTAL]);
        Assert.AreEqual(BANK + ONE, index[KEY + BANK]);
        Assert.AreEqual(TOTAL, index[KEY + ONE]);
    }

    [TestMethod]
    public void RejectsExecutableInstructionsIncompleteChunksAndDuplicatePositions()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => LyricObjectiveIndex.Read(_Script(firstOp: CALL)));
        Assert.ThrowsExactly<InvalidDataException>(() => LyricObjectiveIndex.Read(_Script(duplicate: true)));
        Assert.ThrowsExactly<InvalidDataException>(() => LyricObjectiveIndex.Read(HEADER.AsMemory(START, ONE)));
    }

    private static byte[] _Script(int firstOp = TABLE, bool duplicate = false)
    {
        var keys = new List<string> { GLOBAL, UNIQUE };
        var code = new List<uint> { (uint)firstOp, TABLE + A };
        Array.ForEach(Enumerable.Range(ONE, TOTAL).ToArray(), index =>
        {
            var key = keys.Count;
            keys.Add(KEY + (TOTAL - index + ONE));
            keys.Add((index > BANK ? SECOND : FIRST) + (duplicate ? ONE : (index - ONE) % BANK + ONE));
            code.Add((uint)(LOAD + (REGISTERS - ONE) * A + (key + ONE) * C));
            code.Add((uint)(FIELD + A + (key + CONSTANT) * B + (REGISTERS - ONE) * C));
        });
        code.Add((uint)(FIELD + (CONSTANT + ONE) * B + ONE * C));
        code.Add(SET_GLOBAL);
        code.Add(RETURN);
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes, Encoding.UTF8, leaveOpen: true);
        writer.Write(HEADER);
        writer.Write(START);
        writer.Write(START);
        writer.Write(START);
        writer.Write(new byte[] { START, START, START, REGISTERS });
        writer.Write(code.Count);
        code.ForEach(writer.Write);
        writer.Write(keys.Count);
        keys.ForEach(key =>
        {
            var text = Encoding.UTF8.GetBytes(key);
            writer.Write((byte)STRING);
            writer.Write(text.Length + ONE);
            writer.Write(text);
            writer.Write(byte.MinValue);
        });
        return bytes.ToArray();
    }
}
