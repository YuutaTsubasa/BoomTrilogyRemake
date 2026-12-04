using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

internal enum CatalogMode { Share, Local }

[method: JsonConstructor]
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

[method: JsonConstructor]
internal readonly record struct ShareCatalog(int Version, CatalogMode Mode, AssetLink[] Recipes, BundleItem[] Items)
{
    public const int VERSION = 1;
    public const string INDEX = "catalog.json";

    public static ShareCatalog From(IEnumerable<AssetLink> recipes, BundleItem[] items, CatalogMode mode) =>
        new(VERSION, mode, recipes.OrderBy(r => r.Id, StringComparer.Ordinal).ToArray(), items);
}
