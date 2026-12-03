namespace Boom.Remake.IO;

internal static class BitHelper
{
    public static FileAttributes CombineFlags(params FileAttributes[] flags) =>
        flags.Aggregate(default(FileAttributes), (combined, flag) => combined | flag);
}
