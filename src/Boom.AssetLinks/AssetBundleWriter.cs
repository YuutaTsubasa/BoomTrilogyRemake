using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Boom.Remake.Assets;

internal static class AssetBundleWriter
{
    private static readonly DateTimeOffset ZIP_DOS_EPOCH = new(new DateTime(1980, 1, 1), TimeSpan.Zero);

    internal static void Write(string output, IEnumerable<AssetLink> recipes, OriginalAsset[] originals, string? imported)
        => _Write(output, recipes, originals, imported, null);

    internal static void WriteFromShare(string output, string source, string imported)
    {
        if (Path.GetFullPath(output).Equals(Path.GetFullPath(source), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The output must be separate from the source share bundle.");

        using var share = new BundleArchive(source, CatalogMode.Share);
        _Write(output, share.Catalog.Recipes, [], imported, share);
    }

    private static void _Write(string output, IEnumerable<AssetLink> recipes, OriginalAsset[] originals, string? imported, BundleArchive? share)
    {
        const string DOT = ".";
        var mode = imported == null ? CatalogMode.Share : CatalogMode.Local;
        var extension = mode == CatalogMode.Share ? ShareBundle.EXTENSION : LocalBundleReader.EXTENSION;
        var legacy = mode == CatalogMode.Local && output.EndsWith(LocalBundleReader.LEGACY_EXTENSION, StringComparison.OrdinalIgnoreCase);
        if (!legacy && !output.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Bundle names must end in {extension}.");

        var destination = Path.GetFullPath(output);
        var parent = Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = Path.Combine(parent.FullName, Path.GetRandomFileName());
        var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file)
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
            {
                var total = ShareLimits.EMPTY;
                var items = new List<BundleItem>();
                if (imported != null)
                {
                    var sorted = recipes.OrderBy(recipe => recipe.Id, StringComparer.Ordinal).ToArray();
                    Array.ForEach(sorted, recipe =>
                    {
                        var format = RecipeEnum<AssetFormat>.Name(recipe.Format);
                        var path = Path.Combine(imported, recipe.Id + DOT + format);
                        items.Add(_Add(zip, recipe.Id, format, path, null, mode, total));
                    });
                }

                Array.ForEach(originals, original =>
                {
                    var item = _Add(zip, original.Id, original.Format, original.SourcePath, original.Hash, mode, total);
                    total += item.Length;
                    items.Add(item);
                });
                if (share != null)
                    Array.ForEach(share.Catalog.Items, item =>
                    {
                        using var entry = _Entry(zip, BundleItem.PathFor(item.Id, item.Format));
                        share.CopyOriginal(item.Id, entry);
                        items.Add(item);
                    });
                var index = JsonSerializer.SerializeToUtf8Bytes(ShareCatalog.From(recipes, items.ToArray(), mode), AssetLink.JSON);
                ShareLimits.Check(ShareCatalog.INDEX, index.Length, ShareLimits.CATALOG);
                if (mode == CatalogMode.Share)
                    ShareLimits.CheckTotal(total + index.Length);
                using var stream = _Entry(zip, ShareCatalog.INDEX);
                stream.Write(index);
            }

            if (mode == CatalogMode.Share)
                ShareLimits.Check(output, new FileInfo(temporary).Length, ShareLimits.ARCHIVE);
            else if (recipes.Any(link => link.Format == AssetFormat.Xml))
            {
                using var archive = ZipFile.OpenRead(temporary);
                ConvertedXml.Validate(archive, recipes);
            }

            if (mode == CatalogMode.Local && recipes.Any(link => link.Kind == AssetKind.SoundEvent))
            {
                using var local = new LocalBundleReader(temporary);
                local.VerifyEventLinks();
            }

            File.Move(temporary, destination, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    private static BundleItem _Add(ZipArchive zip, string id, string format, string path, string? expectedHash, CatalogMode mode, long total)
    {
        using var source = File.OpenRead(path);
        ShareLimits.Check(path, source.Length, ShareLimits.ASSET);
        if (mode == CatalogMode.Share)
            ShareLimits.CheckTotal(total + source.Length);
        using var entry = _Entry(zip, BundleItem.PathFor(id, format));
        using var digest = SHA256.Create();
        using var writer = new CryptoStream(entry, digest, CryptoStreamMode.Write);
        if (ConvertedJson.Matches(id, format))
        {
            var content = new byte[checked((int)source.Length)];
            source.ReadExactly(content);
            ConvertedJson.Validate(id, content);
            writer.Write(content);
        }
        else if (ConvertedGlb.Matches(id, format))
        {
            var length = source.Length;
            ConvertedGlb.CopyMetadata(id, source, length, writer);
            source.CopyTo(writer);
            if (source.Position != length)
                throw new InvalidDataException($"GLB length changed while packing {id}.");
        }
        else
            source.CopyTo(writer);
        writer.FlushFinalBlock();
        var hash = Convert.ToHexString(digest.Hash!);
        if (expectedHash != null && !hash.Equals(expectedHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Content differs from the share manifest: {path}");

        return new(id, format, source.Position, hash);
    }

    private static Stream _Entry(ZipArchive zip, string name)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.NoCompression);
        entry.LastWriteTime = ZIP_DOS_EPOCH;
        return entry.Open();
    }
}
