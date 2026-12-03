namespace Boom.Remake.Assets;

internal enum CatalogMode { Share }

internal sealed record BundleItem(string Id, AssetFormat Format, long Length, string Sha256);

internal sealed record ShareCatalog(int Version, CatalogMode Mode, AssetLink[] Recipes, BundleItem[] Items)
{
    private const int VERSION = 1;

    public static ShareCatalog From(IEnumerable<AssetLink> recipes, BundleItem[] items) =>
        new(VERSION, CatalogMode.Share, recipes.OrderBy(r => r.Id, StringComparer.Ordinal).ToArray(), items);
}
