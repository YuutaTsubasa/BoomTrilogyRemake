using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

[method: JsonConstructor]
internal readonly record struct ImportOptions(string? Selector = null, int? Scale = null, ImageFilter? Filter = null,
    int? Kbps = null, string? Entry = null, string? WaveId = null, int? Milliseconds = null,
    string[]? HiddenTranslucentVolumes = null);
