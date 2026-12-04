namespace Boom.Remake.IO;

internal static class BitHelper
{
    private const int UNIT = 1;
    private const ulong ONE = 1;
    public static uint Field(ulong value, int shift, int width) => (uint)((value >> shift) & ((ONE << width) - ONE));
    public static int PowerOfTwo(int exponent) => UNIT << exponent;
    public static long SignedIntegerPart(long value, int fractionBits) => value >> fractionBits;
    public static int GetBits(byte value, int first, int count) => (value >> first) & (PowerOfTwo(count) - UNIT);
    public static bool GetBit(byte value, int index) => GetBits(value, index, UNIT) == UNIT;

    public static FileAttributes CombineFlags(params FileAttributes[] flags) =>
        flags.Aggregate(default(FileAttributes), (combined, flag) => combined | flag);
}
