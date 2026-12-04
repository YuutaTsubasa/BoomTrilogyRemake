namespace Boom.Remake.IO;

internal static class BitHelper
{
    private const ulong ONE = 1;

    public static uint Field(ulong value, int shift, int width) => (uint)((value >> shift) & ((ONE << width) - ONE));

    public static FileAttributes CombineFlags(params FileAttributes[] flags) =>
        flags.Aggregate(default(FileAttributes), (combined, flag) => combined | flag);
}
