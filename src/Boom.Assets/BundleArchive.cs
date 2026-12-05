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
    private readonly Dictionary<string, BundleItem> _items;
    private readonly Lock _gate = new();
    private bool _disposed;
    internal ShareCatalog Catalog => _catalog;

    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP001", Justification = "The ZipArchive takes the file without leaveOpen, so Dispose releases both; the catch closes the file when the archive cannot be read.")]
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

    public bool Contains(string id)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _items.ContainsKey(id);
        }
    }

    public bool TryRead(string id, [NotNullWhen(true)] out byte[]? bytes)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(id);
            if (AssetLink.IdError(id) is string error)
                throw new InvalidDataException($"Asset '{id}': {error}");

            if (!_items.TryGetValue(id, out var item))
            {
                bytes = null;
                return false;
            }

            var entry = _archive.GetEntry(BundleItem.PathFor(id, item.Format))!;
            bytes = _ReadItem(entry, item);
            return true;
        }
    }

    internal ShareCatalog VerifyAll()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var buffer = new byte[BUFFER_SIZE];
            Array.ForEach(_catalog.Items, item => _CopyVerified(_archive, item, buffer, Stream.Null));
            if (_catalog.Mode == CatalogMode.Local)
                ConvertedXml.Validate(_archive, _catalog.Recipes);
            return _catalog;
        }
    }

    private static ShareCatalog _CheckArchive(ZipArchive archive, CatalogMode mode)
    {
        var index = archive.GetEntry(ShareCatalog.INDEX) ?? throw new InvalidDataException($"Missing {ShareCatalog.INDEX}.");
        ShareLimits.Check(index.FullName, index.Length, ShareLimits.CATALOG);
        var catalog = JsonSerializer.Deserialize(_ReadBytes(index), AssetsJsonContext.CONFIGURED.NullableShareCatalog) ?? throw new InvalidDataException("Missing share catalog.");
        if (catalog.Version != ShareCatalog.VERSION)
            throw new InvalidDataException($"Unsupported catalog version {catalog.Version}. Expected {ShareCatalog.VERSION}.");

        if (catalog.Mode != mode)
            throw new InvalidDataException($"Expected CatalogMode {mode}, found {catalog.Mode}.");

        if (!catalog.Recipes.Any() && !catalog.Items.Any())
            throw new InvalidDataException("The catalog must contain at least one recipe or original asset.");

        var recipes = _Recipes(catalog);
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
            _CheckWaves(catalog);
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

    private static Dictionary<string, AssetFormat> _Recipes(ShareCatalog catalog)
    {
        var recipes = new Dictionary<string, AssetFormat>(StringComparer.Ordinal);
        Array.ForEach(catalog.Recipes, recipe =>
        {
            recipe.Validate();
            if (!recipes.TryAdd(recipe.Id, recipe.Format))
                throw new InvalidDataException($"Duplicate recipe ID {recipe.Id}.");
        });
        return recipes;
    }

    private static void _CheckWaves(ShareCatalog catalog)
    {
        if (!catalog.Recipes.Any(link => link.Kind == AssetKind.SoundEvent))
            return;

        var waves = catalog.Recipes.Where(link => link.Kind == AssetKind.Sample && link.Format == AssetFormat.Wav)
            .Select(link => link.Id).ToHashSet(StringComparer.Ordinal);
        Array.ForEach(catalog.Recipes, link =>
        {
            if (link.Kind == AssetKind.SoundEvent && !waves.Contains(link.Parameters.WaveId!))
                throw new InvalidDataException($"Missing WAV recipe {link.Parameters.WaveId} for {link.Id}.");
        });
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
        if (AssetLink.IdError(item.Id) is string error)
            throw new InvalidDataException($"Original asset '{item.Id}': {error}");

        if (!ids.Add(item.Id))
            throw new InvalidDataException($"Duplicate original asset ID {item.Id}.");

        if (!BundleItem.SupportsFormat(item.Format))
            throw new InvalidDataException($"Unsupported bundle item format for {item.Id}: {item.Format}.");

        if (AssetLink.IsReserved(item.Id))
        {
            if (mode == CatalogMode.Share || !recipes.Remove(item.Id, out var format))
                throw new InvalidDataException($"Game prefix is reserved: {item.Id}.");

            if (item.Format != RecipeEnum<AssetFormat>.Name(format))
                throw new InvalidDataException($"Converted asset format differs from recipe {item.Id}.");
        }

        ShareLimits.Check(item.Id, item.Length, ShareLimits.ASSET);
        if (item.Sha256.Length != SHA256_DIGITS || !item.Sha256.All(char.IsAsciiHexDigit))
            throw new InvalidDataException($"{item.Id}: SHA-256 must contain {SHA256_DIGITS} hexadecimal digits.");
    }

    public bool TryCopyMovieTo(string id, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(id);
            if (AssetLink.IdError(id) is string error)
                throw new InvalidDataException($"Asset '{id}': {error}");

            if (!_items.TryGetValue(id, out var item))
                return false;

            if (!ShareLimits.IsMovieEntry(BundleItem.PathFor(id, item.Format)))
                throw new InvalidDataException($"Expected a bundled MP4 for {id}.");

            _CopyVerified(_archive, item, new byte[BUFFER_SIZE], destination);
            return true;
        }
    }

    internal void CopyOriginal(string id, Stream destination)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _CopyVerified(_archive, _items[id], new byte[BUFFER_SIZE], destination);
        }
    }

    private static void _CopyVerified(ZipArchive archive, BundleItem item, byte[] buffer, Stream destination)
    {
        var entry = archive.GetEntry(BundleItem.PathFor(item.Id, item.Format))!;
        if (ConvertedJson.Matches(item.Id, item.Format))
        {
            destination.Write(_ReadItem(entry, item));
            return;
        }

        using var stream = entry.Open();
        using var hash = SHA256.Create();
        using var writer = new CryptoStream(destination, hash, CryptoStreamMode.Write, leaveOpen: true);
        var remaining = ConvertedGlb.Matches(item.Id, item.Format)
            ? ConvertedGlb.CopyMetadata(item.Id, stream, item.Length, writer) : item.Length;
        var blocks = (int)(remaining / buffer.Length);
        Enumerable.Range(START, blocks).ToList().ForEach(_ => Append(buffer.Length));
        Append((int)(remaining % buffer.Length));
        _ExpectEnd(stream, entry.FullName);
        writer.FlushFinalBlock();
        _CheckDigest(item, hash.Hash!);

        void Append(int size)
        {
            var bytes = buffer.AsSpan(START, size);
            stream.ReadExactly(bytes);
            writer.Write(bytes);
        }
    }

    private static byte[] _ReadItem(ZipArchiveEntry entry, BundleItem item)
    {
        var content = _ReadBytes(entry);
        _CheckDigest(item, SHA256.HashData(content));
        if (ConvertedJson.Matches(item.Id, item.Format))
            ConvertedJson.Validate(item.Id, content);
        else if (ConvertedGlb.Matches(item.Id, item.Format))
        {
            using var stream = new MemoryStream(content, writable: false);
            ConvertedGlb.CopyMetadata(item.Id, stream, content.Length, Stream.Null);
        }

        return content;
    }

    private static void _CheckDigest(BundleItem item, byte[] digest)
    {
        if (!Convert.ToHexString(digest).Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"SHA-256 mismatch for {BundleItem.PathFor(item.Id, item.Format)}.");
    }
}
