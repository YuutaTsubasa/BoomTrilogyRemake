using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.IO;

namespace Boom.Remake.Engine;

public readonly record struct CrystalAdventureRecord(int? MostRings, long? FastestTicks, bool RingToken, bool TimeToken);

public static class CrystalAdventureJournal
{
    private const string CRYSTAL = "crystal", RECORDS = "AdventureRecords", CLEARED = "Cleared";

    public static CrystalAdventureRecord RecordClear(SaveSlotFiles slot, string stageId, int rings, long elapsedTicks, int targetRings, long targetTicks)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stageId);
        ArgumentOutOfRangeException.ThrowIfNegative(rings);
        ArgumentOutOfRangeException.ThrowIfNegative(elapsedTicks);
        ArgumentOutOfRangeException.ThrowIfNegative(targetRings);
        ArgumentOutOfRangeException.ThrowIfNegative(targetTicks);
        if (slot.GameKey != CRYSTAL)
            throw new ArgumentException("An adventure clear requires a Crystal save slot.", nameof(slot));

        using var publication = AtomicFile.Publication.Acquire();
        var json = EngineSaveJsonContext.Default;
        var file = new SaveFile<JsonObject>(slot.Path, json.JsonObject);
        var state = file.Read() ?? new JsonObject();
        var records = _Records(state);
        var cleared = _Cleared(state);
        var prior = _Prior(records[stageId], json);
        var best = new CrystalAdventureRecord(Math.Max(rings, prior?.MostRings ?? rings),
            Math.Min(elapsedTicks, prior?.FastestTicks ?? elapsedTicks),
            rings >= targetRings || prior?.RingToken == true, elapsedTicks <= targetTicks || prior?.TimeToken == true);
        var record = records[stageId] as JsonObject ?? new JsonObject();
        record[nameof(CrystalAdventureRecord.MostRings)] = JsonValue.Create(best.MostRings);
        record[nameof(CrystalAdventureRecord.FastestTicks)] = JsonValue.Create(best.FastestTicks);
        record[nameof(CrystalAdventureRecord.RingToken)] = JsonValue.Create(best.RingToken);
        record[nameof(CrystalAdventureRecord.TimeToken)] = JsonValue.Create(best.TimeToken);
        records[stageId] = record;
        if (!cleared.Any(entry => entry is JsonValue value && value.TryGetValue<string>(out var id) && id == stageId))
            cleared.Add((JsonNode?)JsonValue.Create(stageId));

        file.Write(state);
        return best;
    }

    private static CrystalAdventureRecord? _Prior(JsonNode? record, EngineSaveJsonContext json)
    {
        try
        {
            return record?.Deserialize(json.CrystalAdventureRecord);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Invalid adventure record in the save file.", error);
        }
    }

    private static JsonObject _Records(JsonObject state)
    {
        if (state[RECORDS] is null)
            state[RECORDS] = new JsonObject();

        return state[RECORDS] as JsonObject ?? throw new InvalidDataException("Invalid adventure records in the save file.");
    }

    private static JsonArray _Cleared(JsonObject state)
    {
        if (state[CLEARED] is null)
            state[CLEARED] = new JsonArray();

        return state[CLEARED] as JsonArray ?? throw new InvalidDataException("Invalid cleared stages in the save file.");
    }
}
