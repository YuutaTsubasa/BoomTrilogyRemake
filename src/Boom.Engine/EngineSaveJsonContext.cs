using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[JsonSourceGenerationOptions(IncludeFields = true)]
[JsonSerializable(typeof(LyricSaveCard.Journal), TypeInfoPropertyName = "LyricJournal")]
[JsonSerializable(typeof(SaveCardProgress.Journal), TypeInfoPropertyName = "SaveCardJournal")]
[JsonSerializable(typeof(CrystalCompletion))]
[JsonSerializable(typeof(FireIceCompletion))]
internal sealed partial class EngineSaveJsonContext : JsonSerializerContext;
