namespace Boom.Remake.IO;

internal static class BitHelper
{
    public static bool HasFlag(byte value, byte flag) => (value & flag) == flag;
    public static long PowerOfTwo(int exponent)
    {
        const long UNIT = 1;
        return UNIT << exponent;
    }

    public static FileAttributes CombineFlags(params FileAttributes[] flags) =>
        flags.Aggregate(default(FileAttributes), (combined, flag) => combined | flag);
}
