using System.Text.Json;

namespace Boom.Remake.Assets;

internal sealed record class ShareManifest(int Version, Dictionary<string, string> Items)
{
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
