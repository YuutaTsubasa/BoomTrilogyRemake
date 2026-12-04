namespace Boom.Remake.Assets;

internal enum CatalogMode { Share, Local }

internal sealed record class BundleItem(string Id, AssetFormat Format, long Length, string Sha256)
{
    public static string PathFor(string id, AssetFormat format)
    {
        const string DATA = "data/", DOT = ".";
        return DATA + id + DOT + RecipeEnum<AssetFormat>.Name(format);
    }
}

internal sealed record class ShareCatalog(int Version, CatalogMode Mode, AssetLink[] Recipes, BundleItem[] Items)
{
    public const int VERSION = 1;
    public const string INDEX = "catalog.json";

    public static ShareCatalog From(IEnumerable<AssetLink> recipes, BundleItem[] items, CatalogMode mode) =>
        new(VERSION, mode, recipes.OrderBy(r => r.Id, StringComparer.Ordinal).ToArray(), items);
}
