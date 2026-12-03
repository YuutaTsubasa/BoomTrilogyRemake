namespace Boom.Remake.Assets;

internal static class RecipePath
{
    private const char SLASH = '/', BACKSLASH = '\\', COLON = ':';
    private const int ROOT_LENGTH = 1;
    private const string CURRENT = ".", PARENT = "..";

    public static bool IsEntry(string path) => !path.Contains(BACKSLASH) && !path.Contains(COLON)
        && path.Split(SLASH).All(part => !string.IsNullOrWhiteSpace(part) && part is not (CURRENT or PARENT));

    public static bool IsDiscPath(string path) => path.StartsWith(SLASH) && IsEntry(path[ROOT_LENGTH..]);
    public static bool IsFileName(string path) => IsEntry(path) && !path.Contains(SLASH);
}
