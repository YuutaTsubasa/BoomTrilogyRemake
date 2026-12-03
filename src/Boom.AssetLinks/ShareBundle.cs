using System.IO.Compression;
using System.Text.Json;

namespace Boom.Remake.Assets;

public static class ShareBundle
{
    public const string EXTENSION = ".boomshare";
    private const string INDEX = "catalog.json";
    private static readonly DateTimeOffset ZIP_DOS_EPOCH = new(new DateTime(1980, 1, 1), TimeSpan.Zero);

    internal static void Write(string output, IEnumerable<AssetLink> recipes)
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
                var entry = zip.CreateEntry(INDEX, CompressionLevel.NoCompression);
                entry.LastWriteTime = ZIP_DOS_EPOCH;
                using var stream = entry.Open();
                JsonSerializer.Serialize(stream, ShareCatalog.From(recipes), AssetLink.JSON);
            }
            File.Move(temporary, destination, overwrite: true);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }
}
