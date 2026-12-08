using System.Text.Json.Serialization;
using System.Text.Json.Nodes;

namespace Boom.Remake.Engine;

[JsonSourceGenerationOptions(IncludeFields = true)]
[JsonSerializable(typeof(LyricSaveCard.Journal), TypeInfoPropertyName = "LyricJournal")]
[JsonSerializable(typeof(SaveCardProgress.Journal), TypeInfoPropertyName = "SaveCardJournal")]
[JsonSerializable(typeof(CrystalCompletion))]
[JsonSerializable(typeof(FireIceCompletion))]
[JsonSerializable(typeof(CrystalAdventureRecord))]
[JsonSerializable(typeof(JsonObject))]
internal sealed partial class EngineSaveJsonContext : JsonSerializerContext;
