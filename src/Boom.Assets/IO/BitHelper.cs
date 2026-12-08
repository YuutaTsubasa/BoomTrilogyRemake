namespace Boom.Remake.IO;

internal static class BitHelper
{
    private const int UNIT = 1;
    private const ulong ONE = 1;
    private const uint CRC_POLYNOMIAL = 0xEDB88320, CRC_SEED = uint.MaxValue, LOW_BIT = 1, BYTE_MASK = 0xFF;
    private const int FIRST = 0, BYTE_BITS = 8, BYTE_VALUES = 256;
    private static readonly uint[] CRC_TABLE = _CrcTable();

    public static uint Crc32(byte[] data) => ~data.Aggregate(CRC_SEED, (crc, value) => CRC_TABLE[(crc ^ value) & BYTE_MASK] ^ (crc >> BYTE_BITS));
    public static uint Field(ulong value, int shift, int width) => (uint)((value >> shift) & ((ONE << width) - ONE));
    public static int PowerOfTwo(int exponent) => UNIT << exponent;
    public static long SignedIntegerPart(long value, int fractionBits) => value >> fractionBits;
    public static int GetBits(byte value, int first, int count) => (value >> first) & (PowerOfTwo(count) - UNIT);
    public static bool GetBit(byte value, int index) => GetBits(value, index, UNIT) == UNIT;
    public static bool Overlaps(uint left, uint right) => (left & right) != FIRST;

    public static FileAttributes CombineFlags(params FileAttributes[] flags) =>
        flags.Aggregate(default(FileAttributes), (combined, flag) => combined | flag);

    private static uint[] _CrcTable() => [.. Enumerable.Range(FIRST, BYTE_VALUES).Select(index => Enumerable.Range(FIRST, BYTE_BITS)
        .Aggregate((uint)index, (crc, _) => (crc & LOW_BIT) == LOW_BIT ? CRC_POLYNOMIAL ^ (crc >> UNIT) : crc >> UNIT))];
}
