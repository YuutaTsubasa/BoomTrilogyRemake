using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Boom.Remake.Assets;

public static class ShareBundle
{
    public const string EXTENSION = ".boomshare";
    private const string INDEX = "catalog.json";
    private static readonly DateTimeOffset ZIP_DOS_EPOCH = new(new DateTime(1980, 1, 1), TimeSpan.Zero);

    internal static void Write(string output, IEnumerable<AssetLink> recipes, OriginalAsset[] originals)
    {
        if (!output.EndsWith(EXTENSION, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Bundle names must end in {EXTENSION}.");

        var destination = Path.GetFullPath(output);
        var parent = Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = Path.Combine(parent.FullName, Path.GetRandomFileName());
        var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file)
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
            {
                var items = Array.ConvertAll(originals, original => _AddOriginal(zip, original));
                using var stream = _Entry(zip, INDEX);
                JsonSerializer.Serialize(stream, ShareCatalog.From(recipes, items), AssetLink.JSON);
            }
            File.Move(temporary, destination, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }

    private static BundleItem _AddOriginal(ZipArchive zip, OriginalAsset original)
    {
        const string DATA = "data/", DOT = ".";
        using var source = File.OpenRead(original.SourcePath);
        using var entry = _Entry(zip, DATA + original.Id + DOT + RecipeEnum<AssetFormat>.Name(original.Format));
        using var digest = SHA256.Create();
        using var writer = new CryptoStream(entry, digest, CryptoStreamMode.Write);
        source.CopyTo(writer);
        writer.FlushFinalBlock();
        var hash = Convert.ToHexString(digest.Hash!);
        if (!hash.Equals(original.Hash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Content differs from the share manifest: {original.SourcePath}");

        return new(original.Id, original.Format, source.Position, hash);
    }

    private static Stream _Entry(ZipArchive zip, string name)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.NoCompression);
        entry.LastWriteTime = ZIP_DOS_EPOCH;
        return entry.Open();
    }
}
