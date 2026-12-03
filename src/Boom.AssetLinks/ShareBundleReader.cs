using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Boom.Remake.Assets;

internal static class ShareBundleReader
{
    public static ShareCatalog Verify(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        var index = archive.GetEntry(ShareBundle.INDEX) ?? throw new InvalidDataException($"Missing {ShareBundle.INDEX}.");
        using var stream = index.Open();
        var catalog = JsonSerializer.Deserialize<ShareCatalog>(stream, AssetLink.JSON);
        if (catalog?.Version != ShareCatalog.VERSION || catalog.Mode != CatalogMode.Share || !catalog.Recipes.Any())
            throw new InvalidDataException("Expected a version 1 share catalog with at least one recipe.");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        Array.ForEach(catalog.Recipes, recipe =>
        {
            recipe.Validate();
            if (!ids.Add(recipe.Id))
                throw new InvalidDataException($"Duplicate recipe ID {recipe.Id}.");
        });
        var expected = new HashSet<string>(StringComparer.Ordinal) { ShareBundle.INDEX };
        Array.ForEach(catalog.Items, item =>
        {
            if (item == null || AssetLink.IdError(item.Id) != null || OriginalAsset.IsReserved(item.Id) || !ids.Add(item.Id))
                throw new InvalidDataException($"Invalid, reserved or duplicate original asset ID: {item?.Id}.");

            expected.Add(BundleItem.PathFor(item.Id, item.Format));
        });
        if (expected.Count != archive.Entries.Count || !expected.SetEquals(archive.Entries.Select(entry => entry.FullName)))
            throw new InvalidDataException("Archive entries differ from the catalog or contain duplicates.");

        Array.ForEach(catalog.Items, item => _VerifyContent(archive, item));
        return catalog;
    }

    private static void _VerifyContent(ZipArchive archive, BundleItem item)
    {
        var entry = archive.GetEntry(BundleItem.PathFor(item.Id, item.Format))!;
        if (entry.Length != item.Length)
            throw new InvalidDataException($"Length mismatch for {entry.FullName}.");

        using var stream = entry.Open();
        var digest = Convert.ToHexString(SHA256.HashData(stream));
        if (!digest.Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"SHA-256 mismatch for {entry.FullName}.");
    }
}
