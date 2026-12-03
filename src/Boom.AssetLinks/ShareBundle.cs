using System.IO.Compression;
using System.Text.Json;

namespace Boom.Remake.Assets;

internal static class ShareBundle
{
    private const string EXTENSION = ".assets.zip", INDEX = "catalog.json", MODE = "share";
    private const int VERSION = 1, ZIP_YEAR = 1980, FIRST = 1;
    private static readonly DateTimeOffset EPOCH = new(ZIP_YEAR, FIRST, FIRST, default, default, default, TimeSpan.Zero);

    public static void Write(string output, IEnumerable<AssetLink> recipes)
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
                entry.LastWriteTime = EPOCH;
                using var stream = entry.Open();
                JsonSerializer.Serialize(stream, new { Version = VERSION, Mode = MODE,
                    Recipes = recipes.OrderBy(r => r.Id, StringComparer.Ordinal), Items = Array.Empty<object>() }, AssetLink.JSON);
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
