namespace Boom.Remake.Assets;

internal enum CatalogMode { Share, Local }

[method: System.Text.Json.Serialization.JsonConstructor]
internal readonly record struct BundleItem(string Id, string Format, long Length, string Sha256)
{
    private static readonly HashSet<string> FORMATS = Enum.GetValues<AssetFormat>()
        .Select(RecipeEnum<AssetFormat>.Name).Concat(["txt", "ttf", "ogg", "webp"]).ToHashSet(StringComparer.Ordinal);

    public static bool SupportsFormat(string format) => FORMATS.Contains(format);

    public static string PathFor(string id, string format)
    {
        const string DATA = "data/", DOT = ".";
        return DATA + id + DOT + format;
    }
}

internal sealed class ShareCatalog(int version, CatalogMode mode, AssetLink[] recipes, BundleItem[] items)
{
    public int Version { get; } = version;
    public CatalogMode Mode { get; } = mode;
    public AssetLink[] Recipes { get; } = recipes;
    public BundleItem[] Items { get; } = items;

    public const int VERSION = 1;
    public const string INDEX = "catalog.json";

    public static ShareCatalog From(IEnumerable<AssetLink> recipes, BundleItem[] items, CatalogMode mode) =>
        new(VERSION, mode, recipes.OrderBy(r => r.Id, StringComparer.Ordinal).ToArray(), items);
}
