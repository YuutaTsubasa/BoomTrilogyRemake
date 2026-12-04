using System.Diagnostics.CodeAnalysis;

namespace Boom.Remake.Assets;

public sealed class LocalBundleReader(string path) : IDisposable
{
    private readonly BundleArchive _archive = new(path, CatalogMode.Local);

    public byte[] Read(string id) => TryRead(id, out var bytes) ? bytes
        : throw new FileNotFoundException($"No asset with ID '{id}' in this local bundle.");

    public bool TryRead(string id, [NotNullWhen(true)] out byte[]? bytes) => _archive.TryRead(id, out bytes);

    public void Verify() => _archive.VerifyAll();

    public void Dispose() => _archive.Dispose();
}
