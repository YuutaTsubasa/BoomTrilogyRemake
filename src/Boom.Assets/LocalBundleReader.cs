using System.Diagnostics.CodeAnalysis;

namespace Boom.Remake.Assets;

public sealed class LocalBundleReader(string path) : IDisposable
{
    internal const string EXTENSION = ".boomassets", LEGACY_EXTENSION = ".assets.zip";
    public const string DEFAULT_FILE = "boom" + EXTENSION;
    public const string LEGACY_FILE = "boom" + LEGACY_EXTENSION;
    private readonly BundleArchive _archive = new(path, CatalogMode.Local);

    public byte[] Read(string id) => TryRead(id, out var bytes) ? bytes
        : throw new FileNotFoundException($"No asset with ID '{id}' in this local bundle.");

    public bool Contains(string id) => _archive.Contains(id);

    public bool TryRead(string id, [NotNullWhen(true)] out byte[]? bytes) => _archive.TryRead(id, out bytes);

    public bool TryReadSoundEvent(string id, out BundledSoundEvent sound)
    {
        if (!TryRead(id, out var content))
        {
            sound = default;
            return false;
        }

        var recipe = _archive.Catalog.Recipes.SingleOrDefault(link => link.Id == id);
        if (recipe.Kind != AssetKind.SoundEvent)
            throw new InvalidDataException($"Expected a sound-event recipe for {id}.");

        var item = PcmEvent.Read(content, recipe);
        sound = new(item, PcmWaveReader.Read(Read(item.WaveId)));
        return true;
    }

    public bool TryCopyMovieTo(string id, Stream destination) => _archive.TryCopyMovieTo(id, destination);

    public bool AllowsUnnamedMovieCaptions(string id) => _archive.Catalog.Recipes.Any(link =>
        link.Id == id && link.Kind == AssetKind.MovieCaptions && MovieCaptionRecipe.IsWiiMovie(link));

    public void Verify()
    {
        _archive.VerifyAll();
        VerifyEventLinks();
    }

    internal void VerifyEventLinks() => Array.ForEach(_archive.Catalog.Recipes, link =>
    {
        if (link.Kind == AssetKind.SoundEvent)
            PcmEvent.Read(Read(link.Id), link);
    });

    public void Dispose() => _archive.Dispose();
}
