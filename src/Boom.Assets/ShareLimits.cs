namespace Boom.Remake.Assets;

internal static class ShareLimits
{
    private const long MIB = 1024 * 1024;
    public const long CATALOG = 16 * MIB, ASSET = 256 * MIB, CONTENT = 512 * MIB, ARCHIVE = 1024 * MIB;
    public const long EMPTY = 0;
    private const string EXPANDED = "Expanded bundle", MOVIE_EXTENSION = ".mp4";

    public static bool IsMovieEntry(string entry) => entry.EndsWith(MOVIE_EXTENSION, StringComparison.Ordinal);

    public static void CheckAsset(string entry, long length, CatalogMode mode) =>
        Check(entry, length, mode == CatalogMode.Local && IsMovieEntry(entry) ? long.MaxValue : ASSET);

    public static void CheckTotal(long length) => Check(EXPANDED, length, CONTENT);

    public static void Check(string name, long length, long limit)
    {
        if (length < EMPTY || length > limit)
            throw new InvalidDataException($"{name}: expected a byte length from zero to {limit}, found {length}.");
    }
}
