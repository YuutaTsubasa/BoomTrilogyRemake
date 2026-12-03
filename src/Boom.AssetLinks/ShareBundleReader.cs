using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Boom.Remake.Assets;

internal static class ShareBundleReader
{
    private const int START = 0, END_OF_STREAM = -1;
    public static ShareCatalog Verify(string path)
    {
        using var file = File.OpenRead(path);
        ShareLimits.Check(path, file.Length, ShareLimits.ARCHIVE);
        using var archive = new ZipArchive(file, ZipArchiveMode.Read);
        var index = archive.GetEntry(ShareBundle.INDEX) ?? throw new InvalidDataException($"Missing {ShareBundle.INDEX}.");
        ShareLimits.Check(index.FullName, index.Length, ShareLimits.CATALOG);
        var catalog = _ReadCatalog(index);
        if (catalog.Version != ShareCatalog.VERSION)
            throw new InvalidDataException($"Unsupported catalog version {catalog.Version}. Expected {ShareCatalog.VERSION}.");

        if (!catalog.Recipes.Any())
            throw new InvalidDataException("The catalog must contain at least one recipe.");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        Array.ForEach(catalog.Recipes, recipe =>
        {
            recipe.Validate();
            if (!ids.Add(recipe.Id))
                throw new InvalidDataException($"Duplicate recipe ID {recipe.Id}.");
        });
        var expected = new HashSet<string>(StringComparer.Ordinal) { ShareBundle.INDEX };
        var total = index.Length;
        Array.ForEach(catalog.Items, item =>
        {
            _CheckItem(item, ids);
            total += item.Length;
            ShareLimits.CheckTotal(total);
            expected.Add(BundleItem.PathFor(item.Id, item.Format));
        });
        if (expected.Count != archive.Entries.Count || !expected.SetEquals(archive.Entries.Select(entry => entry.FullName)))
            throw new InvalidDataException("Archive entries differ from the catalog or contain duplicates.");

        const int BUFFER_SIZE = 64 * 1024;
        var buffer = new byte[BUFFER_SIZE];
        Array.ForEach(catalog.Items, item => _VerifyContent(archive, item, buffer));
        return catalog;
    }

    private static ShareCatalog _ReadCatalog(ZipArchiveEntry index)
    {
        using var stream = index.Open();
        var bytes = new byte[checked((int)index.Length)];
        stream.ReadExactly(bytes);
        _ExpectEnd(stream, index.FullName);
        return JsonSerializer.Deserialize<ShareCatalog>(bytes, AssetLink.JSON) ?? throw new InvalidDataException("Missing share catalog.");
    }

    private static void _ExpectEnd(Stream stream, string name)
    {
        if (stream.ReadByte() != END_OF_STREAM)
            throw new InvalidDataException($"Expanded length exceeds the declared size of {name}.");
    }

    private static void _CheckItem(BundleItem item, HashSet<string> ids)
    {
        const int SHA256_DIGITS = SHA256.HashSizeInBytes * 2;
        if (item == null)
            throw new InvalidDataException("Null item in the share catalog.");

        if (AssetLink.IdError(item.Id) is string error)
            throw new InvalidDataException($"Original asset '{item.Id}': {error}");

        if (OriginalAsset.IsReserved(item.Id))
            throw new InvalidDataException($"Game prefix is reserved: {item.Id}.");

        if (!ids.Add(item.Id))
            throw new InvalidDataException($"Duplicate original asset ID {item.Id}.");

        ShareLimits.Check(item.Id, item.Length, ShareLimits.ASSET);
        if (item.Sha256.Length != SHA256_DIGITS || !item.Sha256.All(char.IsAsciiHexDigit))
            throw new InvalidDataException($"{item.Id}: SHA-256 must contain {SHA256_DIGITS} hexadecimal digits.");
    }

    private static void _VerifyContent(ZipArchive archive, BundleItem item, byte[] buffer)
    {
        var entry = archive.GetEntry(BundleItem.PathFor(item.Id, item.Format))!;
        if (entry.Length != item.Length)
            throw new InvalidDataException($"Length mismatch for {entry.FullName}.");

        using var stream = entry.Open();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var blocks = (int)(item.Length / buffer.Length);
        Enumerable.Range(START, blocks).ToList().ForEach(_ => Append(buffer.Length));
        Append((int)(item.Length % buffer.Length));
        _ExpectEnd(stream, entry.FullName);
        var digest = Convert.ToHexString(hash.GetHashAndReset());
        if (!digest.Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"SHA-256 mismatch for {entry.FullName}.");

        void Append(int size)
        {
            var bytes = buffer.AsSpan(START, size);
            stream.ReadExactly(bytes);
            hash.AppendData(bytes);
        }
    }
}
