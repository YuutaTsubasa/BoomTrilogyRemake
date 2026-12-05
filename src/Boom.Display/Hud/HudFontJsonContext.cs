using System.Text.Json.Serialization;

namespace Boom.Remake.Display.Hud;

[JsonSerializable(typeof(HudFontMetrics?))]
internal sealed partial class HudFontJsonContext : JsonSerializerContext;
