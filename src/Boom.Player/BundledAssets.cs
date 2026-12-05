namespace Boom.Remake.Player;

public static class BundledAssets
{
    public const string BUNDLE_FILE = "boom.local.boomassets", MENU = "menu";
    public const string PACKAGED_BUNDLE = "boom.boomassets", LEGACY_BUNDLE = "boom.assets.zip";
    private const string PARENT = "..", RESOURCES = "Resources", PSN_PREFIX = "-psn_";

    public static string? FindDefault(string baseDirectory)
    {
        if (string.IsNullOrWhiteSpace(baseDirectory))
            return null;

        string[] candidates =
        [
            Path.Combine(baseDirectory, BUNDLE_FILE),
            Path.GetFullPath(Path.Combine(baseDirectory, PARENT, RESOURCES, BUNDLE_FILE)),
            Path.Combine(baseDirectory, PACKAGED_BUNDLE),
            Path.Combine(baseDirectory, LEGACY_BUNDLE)
        ];
        return candidates.FirstOrDefault(File.Exists);
    }

    public static string[] DefaultMenuArgs(string[] args, string baseDirectory)
    {
        var effective = args.Where(arg => !arg.StartsWith(PSN_PREFIX, StringComparison.Ordinal)).ToArray();
        if (effective.Any())
            return effective;

        return FindDefault(baseDirectory) is { } bundle ? [MENU, bundle] : effective;
    }
}
