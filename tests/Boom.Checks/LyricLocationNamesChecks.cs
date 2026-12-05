using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Assets.WiiU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LyricLocationNamesChecks
{
    private const int START = 0, HEADER = 16, WORD = sizeof(uint), UNIT = sizeof(char), COLUMNS = 2, MAPPED = 22;
    private const string TEXT = "場所", ROAD = "road_h2-r5", DESTINATION = "level05_sunkenruins", UNNAMED = "vehicle_09-bi";
    private const uint SUNKEN_RUINS = 0xad824059;
    private static readonly uint[] IDS = [0xaaef8440, 0x26333e9a, 0x33e6d5fa, 0x44e1e56c, 0xc1f456af, 0xda8570cf, 0xbf3a6f20,
        0x4a6ff55e, SUNKEN_RUINS, 0x348b11e3, 0xaee1164a, 0x438c2175, 0xa4340c72, 0xc4f38597];

    [TestMethod]
    public void ReadsTheLocalizedUtf16ValueAndResolvesRoadsToTheirDestination()
    {
        var names = LyricLocationNames.Read(_Table());
        Assert.HasCount(MAPPED, names);
        Assert.AreEqual(TEXT + Array.IndexOf(IDS, SUNKEN_RUINS), names[ROAD]);
        Assert.AreEqual(names[ROAD], names[DESTINATION]);
        Assert.IsFalse(names.ContainsKey(UNNAMED));
    }

    [TestMethod]
    public void RejectsInvalidBoundariesAndRepeatedOrMissingKeys()
    {
        var table = _Table();
        Assert.ThrowsExactly<InvalidDataException>(() => LyricLocationNames.Read(table.AsMemory(START, HEADER)));
        BinaryPrimitives.WriteUInt32BigEndian(table.AsSpan(HEADER + IDS.Length * WORD), uint.MaxValue);
        Assert.ThrowsExactly<InvalidDataException>(() => LyricLocationNames.Read(table));
        table = _Table();
        BinaryPrimitives.WriteUInt32BigEndian(table.AsSpan(HEADER), IDS.Last());
        Assert.ThrowsExactly<InvalidDataException>(() => LyricLocationNames.Read(table));
        BinaryPrimitives.WriteUInt32BigEndian(table.AsSpan(HEADER), uint.MaxValue);
        Assert.ThrowsExactly<InvalidDataException>(() => LyricLocationNames.Read(table));
    }

    private static byte[] _Table()
    {
        var pool = HEADER + IDS.Length * WORD * COLUMNS;
        var strings = Enumerable.Range(START, IDS.Length).Select(i => Encoding.BigEndianUnicode.GetBytes(TEXT + i + char.MinValue)).ToArray();
        var table = new byte[pool + strings.Sum(value => value.Length)];
        BinaryPrimitives.WriteInt32BigEndian(table, IDS.Length);
        var next = pool;
        Array.ForEach(Enumerable.Range(START, IDS.Length).ToArray(), i =>
        {
            BinaryPrimitives.WriteUInt32BigEndian(table.AsSpan(HEADER + i * WORD), IDS[i]);
            BinaryPrimitives.WriteInt32BigEndian(table.AsSpan(HEADER + (IDS.Length + i) * WORD), (next - pool) / UNIT);
            strings[i].CopyTo(table, next);
            next += strings[i].Length;
        });
        return table;
    }
}
