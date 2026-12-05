using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectRequiredConstructorParameters = true,
    RespectNullableAnnotations = true,
    AllowDuplicateProperties = false)]
[JsonSerializable(typeof(ShareCatalog))]
[JsonSerializable(typeof(ShareCatalog?))]
[JsonSerializable(typeof(AssetLink))]
[JsonSerializable(typeof(PcmEvent))]
[JsonSerializable(typeof(PcmEvent?))]
internal sealed partial class AssetsJsonContext : JsonSerializerContext
{
    internal static readonly AssetsJsonContext CONFIGURED = new(new JsonSerializerOptions(Assets.AssetLink.JSON));
}
