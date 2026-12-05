using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

[JsonSerializable(typeof(ShareCatalog))]
[JsonSerializable(typeof(ShareCatalog?))]
[JsonSerializable(typeof(AssetLink))]
[JsonSerializable(typeof(PcmEvent))]
[JsonSerializable(typeof(PcmEvent?))]
internal sealed partial class AssetsJsonContext : JsonSerializerContext
{
    internal static readonly AssetsJsonContext CONFIGURED = new(new JsonSerializerOptions(Assets.AssetLink.JSON));
}
