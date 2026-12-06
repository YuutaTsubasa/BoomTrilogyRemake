using System.Text.Json.Serialization;

namespace Boom.Remake.Player.Lyric;

[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class LyricTipsJsonContext : JsonSerializerContext;
