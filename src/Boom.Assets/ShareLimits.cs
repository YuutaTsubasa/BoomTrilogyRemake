namespace Boom.Remake.Assets;

internal static class ShareLimits
{
    private const long MIB = 1024 * 1024;
    public const long CATALOG = 16 * MIB, ASSET = 256 * MIB, CONTENT = 512 * MIB, ARCHIVE = 1024 * MIB;
    public const long EMPTY = 0;
    private const string EXPANDED = "Expanded bundle";

    public static void CheckAsset(string name, long length, AssetFormat format, CatalogMode mode) =>
        Check(name, length, mode == CatalogMode.Local && format == AssetFormat.Mp4 ? long.MaxValue : ASSET);

    public static void CheckTotal(long length) => Check(EXPANDED, length, CONTENT);

    public static void Check(string name, long length, long limit)
    {
        if (length < EMPTY || length > limit)
            throw new InvalidDataException($"{name}: expected a byte length from zero to {limit}, found {length}.");
    }
}
