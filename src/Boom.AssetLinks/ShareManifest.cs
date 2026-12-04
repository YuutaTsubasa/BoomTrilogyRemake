using System.Text.Json;

namespace Boom.Remake.Assets;

internal sealed class ShareManifest(int version, Dictionary<string, string> items)
{
    public int Version { get; } = version;
    public Dictionary<string, string> Items { get; } = items;

    private const int SCHEMA = 1;

    public static ShareManifest Read(string path)
    {
        using var stream = File.OpenRead(path);
        var manifest = JsonSerializer.Deserialize<ShareManifest>(stream, AssetLink.JSON);
        if (manifest?.Version != SCHEMA)
            throw new InvalidDataException($"Expected share manifest version {SCHEMA}.");

        return manifest;
    }
}
