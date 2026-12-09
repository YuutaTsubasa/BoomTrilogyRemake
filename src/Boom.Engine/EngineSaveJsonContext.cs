using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

[JsonSourceGenerationOptions(IncludeFields = true)]
[JsonSerializable(typeof(LyricSaveCard.Journal), TypeInfoPropertyName = "LyricJournal")]
[JsonSerializable(typeof(SaveCardProgress.Journal), TypeInfoPropertyName = "SaveCardJournal")]
[JsonSerializable(typeof(CrystalCompletion))]
[JsonSerializable(typeof(FireIceCompletion))]
[JsonSerializable(typeof(CrystalAdventureRecord))]
[JsonSerializable(typeof(CrystalCheckpointSave))]
internal sealed partial class EngineSaveJsonContext : JsonSerializerContext;
