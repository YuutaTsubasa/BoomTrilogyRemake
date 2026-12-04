using Boom.Remake.Assets.WiiU;

namespace Boom.Remake.Assets.Lyric;

internal sealed class ArenaCookSource
{
    private readonly string? _path;
    private readonly IReadOnlyDictionary<string, CryArchiveEntry>? _entries;

    public ArenaCookSource(string path)
    {
        _path = path;
        if (File.Exists(path))
            _entries = _Index(File.ReadAllBytes(path));
        else if (!Directory.Exists(path))
            throw new FileNotFoundException("Missing extracted directory or level archive.", path);
    }

    public ArenaCookSource(ReadOnlyMemory<byte> archive) => _entries = _Index(archive);

    private static IReadOnlyDictionary<string, CryArchiveEntry> _Index(ReadOnlyMemory<byte> archive) =>
        CryArchive.DefaultAssets(CryArchive.Read(archive)).ToDictionary(entry => entry.Name, StringComparer.OrdinalIgnoreCase);

    public ReadOnlyMemory<byte>? Read(string name)
    {
        if (_entries != null)
            return _entries.TryGetValue(name, out var entry) ? entry.Decode() : (ReadOnlyMemory<byte>?)null;

        var path = Path.Combine(_path!, name);
        return File.Exists(path) ? File.ReadAllBytes(path) : (ReadOnlyMemory<byte>?)null;
    }

    public ReadOnlyMemory<byte> Required(string name) => Read(name) ?? throw new FileNotFoundException($"Missing arena source {name}.", name);
}
