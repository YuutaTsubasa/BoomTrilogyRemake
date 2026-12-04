using System.Diagnostics.CodeAnalysis;

namespace Boom.Remake.Assets;

public sealed class ShareBundleReader(string path) : IDisposable
{
    private readonly BundleArchive _archive = new(path, CatalogMode.Share);

    public byte[] ReadOriginal(string id) => TryReadOriginal(id, out var bytes) ? bytes
        : throw new FileNotFoundException($"No original asset with ID '{id}' in this share bundle.");

    public bool TryReadOriginal(string id, [NotNullWhen(true)] out byte[]? bytes) => _archive.TryRead(id, out bytes);

    internal ShareCatalog VerifyAll() => _archive.VerifyAll();

    public void Dispose() => _archive.Dispose();
}
