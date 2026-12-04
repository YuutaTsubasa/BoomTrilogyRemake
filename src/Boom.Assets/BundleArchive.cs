using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Boom.Remake.Assets;

internal sealed class BundleArchive : IDisposable
{
    private const int START = 0, END_OF_STREAM = -1;
    private const int BUFFER_SIZE = 64 * 1024;
    private readonly ZipArchive _archive;
    private readonly ShareCatalog _catalog;
    public ShareCatalog Catalog => _catalog;
    private readonly Dictionary<string, BundleItem> _items;
    private readonly Lock _gate = new();
    private bool _disposed;

    public BundleArchive(string path, CatalogMode mode)
    {
        var file = File.OpenRead(path);
        try
        {
            if (mode == CatalogMode.Share)
                ShareLimits.Check(path, file.Length, ShareLimits.ARCHIVE);
            _archive = new ZipArchive(file, ZipArchiveMode.Read);
            _catalog = _CheckArchive(_archive, mode);
            _items = _catalog.Items.ToDictionary(item => item.Id, StringComparer.Ordinal);
        }
        catch
        {
            _archive?.Dispose();
            file.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _archive.Dispose();
            _disposed = true;
        }
    }

    public bool TryRead(string id, [NotNullWhen(true)] out byte[]? bytes)
    {
        lock (_gate)
        {
            if (!_TryFind(id, out var item))
            {
                bytes = null;
                return false;
            }

            var entry = _archive.GetEntry(BundleItem.PathFor(id, item.Format))!;
            ShareLimits.Check(id, item.Length, ShareLimits.ASSET);
            var content = _ReadBytes(entry);
            _CheckDigest(item, SHA256.HashData(content));
            bytes = content;
            return true;
        }
    }

    public bool TryCopyMovieTo(string id, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_gate)
        {
            if (!_TryFind(id, out var item))
                return false;

            if (!ShareLimits.IsMovieEntry(BundleItem.PathFor(id, item.Format)))
                throw new InvalidDataException($"Expected a bundled MP4 for {id}.");

            _CopyVerified(_archive, item, new byte[BUFFER_SIZE], destination);
            return true;
        }
    }

    private bool _TryFind(string id, [NotNullWhen(true)] out BundleItem? item)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(id);
        if (AssetLink.IdError(id) is string error)
            throw new InvalidDataException($"Asset '{id}': {error}");

        return _items.TryGetValue(id, out item);
    }

    internal ShareCatalog VerifyAll()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var buffer = new byte[BUFFER_SIZE];
            Array.ForEach(_catalog.Items, item => _CopyVerified(_archive, item, buffer, Stream.Null));
            return _catalog;
        }
    }

    private static ShareCatalog _CheckArchive(ZipArchive archive, CatalogMode mode)
    {
        var index = archive.GetEntry(ShareCatalog.INDEX) ?? throw new InvalidDataException($"Missing {ShareCatalog.INDEX}.");
        ShareLimits.Check(index.FullName, index.Length, ShareLimits.CATALOG);
        var catalog = JsonSerializer.Deserialize<ShareCatalog>(BundleJson.Payload(_ReadBytes(index)), AssetLink.JSON) ?? throw new InvalidDataException("Missing share catalog.");
        if (catalog.Version != ShareCatalog.VERSION)
            throw new InvalidDataException($"Unsupported catalog version {catalog.Version}. Expected {ShareCatalog.VERSION}.");

        if (catalog.Mode != mode)
            throw new InvalidDataException($"Expected CatalogMode {mode}, found {catalog.Mode}.");

        if (!catalog.Recipes.Any())
            throw new InvalidDataException("The catalog must contain at least one recipe.");

        var recipes = new Dictionary<string, AssetFormat>(StringComparer.Ordinal);
        Array.ForEach(catalog.Recipes, recipe =>
        {
            recipe.Validate();
            if (!recipes.TryAdd(recipe.Id, recipe.Format))
                throw new InvalidDataException($"Duplicate recipe ID {recipe.Id}.");
        });
        var expected = new HashSet<string>(StringComparer.Ordinal) { ShareCatalog.INDEX };
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var total = index.Length;
        Array.ForEach(catalog.Items, item =>
        {
            _CheckItem(item, ids, recipes, mode);
            if (mode == CatalogMode.Share)
            {
                total += item.Length;
                ShareLimits.CheckTotal(total);
            }
            expected.Add(BundleItem.PathFor(item.Id, item.Format));
        });
        if (mode == CatalogMode.Local)
        {
            var waves = catalog.Recipes.Where(link => link.Kind == AssetKind.Sample && link.Format == AssetFormat.Wav)
                .Select(link => link.Id).ToHashSet(StringComparer.Ordinal);
            Array.ForEach(catalog.Recipes, link =>
            {
                if (link.Kind == AssetKind.SoundEvent && !waves.Contains(link.Parameters.WaveId!))
                    throw new InvalidDataException($"Missing WAV recipe {link.Parameters.WaveId} for {link.Id}.");
            });
        }
        if (mode == CatalogMode.Local && recipes.Any())
            throw new InvalidDataException($"Missing converted asset {recipes.Keys.First()}.");

        if (expected.Count != archive.Entries.Count || !expected.SetEquals(archive.Entries.Select(entry => entry.FullName)))
            throw new InvalidDataException("Archive entries differ from the catalog or contain duplicates.");

        Array.ForEach(catalog.Items, item =>
        {
            var entry = archive.GetEntry(BundleItem.PathFor(item.Id, item.Format))!;
            if (entry.Length != item.Length)
                throw new InvalidDataException($"Length mismatch for {entry.FullName}.");
        });
        return catalog;
    }

    private static byte[] _ReadBytes(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        var bytes = new byte[checked((int)entry.Length)];
        stream.ReadExactly(bytes);
        _ExpectEnd(stream, entry.FullName);
        return bytes;
    }

    private static void _ExpectEnd(Stream stream, string name)
    {
        if (stream.ReadByte() != END_OF_STREAM)
            throw new InvalidDataException($"Expanded length exceeds the declared size of {name}.");
    }

    private static void _CheckItem(BundleItem item, HashSet<string> ids, Dictionary<string, AssetFormat> recipes, CatalogMode mode)
    {
        const int SHA256_DIGITS = SHA256.HashSizeInBytes * 2;
        if (item == null)
            throw new InvalidDataException("Null item in the share catalog.");

        if (AssetLink.IdError(item.Id) is string error)
            throw new InvalidDataException($"Original asset '{item.Id}': {error}");

        if (!ids.Add(item.Id))
            throw new InvalidDataException($"Duplicate original asset ID {item.Id}.");

        if (AssetLink.IsReserved(item.Id))
        {
            if (mode == CatalogMode.Share || !recipes.Remove(item.Id, out var format))
                throw new InvalidDataException($"Game prefix is reserved: {item.Id}.");

            if (item.Format != format)
                throw new InvalidDataException($"Converted asset format differs from recipe {item.Id}.");
        }
        ShareLimits.CheckAsset(BundleItem.PathFor(item.Id, item.Format), item.Length, mode);
        if (item.Sha256.Length != SHA256_DIGITS || !item.Sha256.All(char.IsAsciiHexDigit))
            throw new InvalidDataException($"{item.Id}: SHA-256 must contain {SHA256_DIGITS} hexadecimal digits.");
    }

    private static void _CopyVerified(ZipArchive archive, BundleItem item, byte[] buffer, Stream destination)
    {
        var entry = archive.GetEntry(BundleItem.PathFor(item.Id, item.Format))!;
        using var stream = entry.Open();
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Enumerable.InfiniteSequence((long)START, buffer.LongLength).First(offset =>
        {
            var remaining = item.Length - offset;
            var size = (int)Math.Min(remaining, buffer.Length);
            var bytes = buffer.AsSpan(START, size);
            stream.ReadExactly(bytes);
            hash.AppendData(bytes);
            destination.Write(bytes);
            return size == remaining;
        });
        _ExpectEnd(stream, entry.FullName);
        _CheckDigest(item, hash.GetHashAndReset());
    }

    private static void _CheckDigest(BundleItem item, byte[] digest)
    {
        if (!Convert.ToHexString(digest).Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"SHA-256 mismatch for {BundleItem.PathFor(item.Id, item.Format)}.");
    }
}
