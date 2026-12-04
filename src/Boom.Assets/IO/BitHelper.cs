namespace Boom.Remake.IO;

internal static class BitHelper
{
    private const int UNIT = 1;
    public static int PowerOfTwo(int exponent) => UNIT << exponent;
    public static long SignedIntegerPart(long value, int fractionBits) => value >> fractionBits;

    public static FileAttributes CombineFlags(params FileAttributes[] flags) =>
        flags.Aggregate(default(FileAttributes), (combined, flag) => combined | flag);
}
