using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

[method: JsonConstructor]
internal readonly record struct ShareManifest(int Version, Dictionary<string, string> Items)
{
    private const int SCHEMA = 1;

    public static ShareManifest Read(string path)
    {
        using var stream = File.OpenRead(path);
        if (JsonSerializer.Deserialize<ShareManifest?>(stream, AssetLink.JSON) is not { Version: SCHEMA } manifest)
            throw new InvalidDataException($"Expected share manifest version {SCHEMA}.");

        return manifest;
    }
}
