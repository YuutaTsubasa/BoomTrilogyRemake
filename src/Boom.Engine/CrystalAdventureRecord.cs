using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Boom.Remake.Engine;

public readonly record struct CrystalAdventureRecord(int? MostRings, long? FastestTicks, bool RingToken, bool TimeToken);

[method: JsonConstructor]
internal readonly record struct CrystalCheckpointSave([property: JsonRequired] string Layout, [property: JsonRequired] int Index,
    [property: JsonRequired] long Ticks, [property: JsonRequired] int Rings, [property: JsonRequired] int[] Collected,
    int Actor = CrystalCheckpointSave.FIRST_ACTOR, int[]? CollectedShields = null, bool Shielded = false, int[]? CollectedTreasures = null, float? Depth = null,
    int[]? Visited = null)
{
    private const int FIRST_ACTOR = 0;
}

public static class CrystalAdventureJournal
{
    private const string CRYSTAL = "crystal", RECORDS = "AdventureRecords", CLEARED = "Cleared";
    private const string COUNTS = "CrystalCounts", CHECKPOINTS = "PlanarCheckpoints", TREASURES = "Treasures";
    private const int NO_TOKENS = 0, MAX_PERCENT = 100;

    public static CrystalAdventureRecord RecordClear(SaveSlotFiles slot, string stageId, int rings, long elapsedTicks, int targetRings, long targetTicks,
        string? checkpointLayout = null, IEnumerable<string>? treasures = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stageId);
        ArgumentOutOfRangeException.ThrowIfNegative(rings);
        ArgumentOutOfRangeException.ThrowIfNegative(elapsedTicks);
        ArgumentOutOfRangeException.ThrowIfNegative(targetRings);
        ArgumentOutOfRangeException.ThrowIfNegative(targetTicks);
        if (slot.GameKey != CRYSTAL)
            throw new ArgumentException("An adventure clear requires a Crystal save slot.", nameof(slot));

        return SaveFile<JsonObject>.UpdateObject(slot.Path, state =>
        {
            var result = _RecordClear(state, stageId, rings, elapsedTicks, targetRings, targetTicks);
            if (treasures is not null)
                _RecordTreasures(state, stageId, treasures);

            if (checkpointLayout is not null && state[CHECKPOINTS] is JsonObject checkpoints
                && _Checkpoint(checkpoints[stageId]) is {} saved && saved.Layout == checkpointLayout)
                checkpoints.Remove(stageId);

            return result;
        });
    }

    internal static CrystalCheckpointSave? ReadCheckpoint(SaveSlotFiles slot, string stageId, string layout)
    {
        var state = SaveFile<JsonObject>.ReadObject(slot.Path);
        if (state?[CHECKPOINTS] is not JsonObject checkpoints || _Checkpoint(checkpoints[stageId]) is not {} saved || saved.Layout != layout)
            return null;

        return saved;
    }

    internal static void WriteCheckpoint(SaveSlotFiles slot, string stageId, CrystalCheckpointSave snapshot)
    {
        if (slot.GameKey != CRYSTAL)
            throw new ArgumentException("An adventure checkpoint requires a Crystal save slot.", nameof(slot));

        SaveFile<JsonObject>.UpdateObject(slot.Path, state =>
        {
            state[CHECKPOINTS] ??= new JsonObject();
            if (state[CHECKPOINTS] is not JsonObject checkpoints)
                throw new InvalidDataException("Invalid planar checkpoint records in the save file.");

            checkpoints[stageId] = JsonSerializer.SerializeToNode(snapshot, EngineSaveJsonContext.Default.CrystalCheckpointSave);
            return snapshot;
        });
    }

    private static CrystalCheckpointSave? _Checkpoint(JsonNode? node)
    {
        try { return node?.Deserialize(EngineSaveJsonContext.Default.CrystalCheckpointSave); }
        catch (JsonException) { return null; }
    }

    private static CrystalAdventureRecord _RecordClear(JsonObject state, string stageId, int rings, long elapsedTicks, int targetRings, long targetTicks)
    {
        var json = EngineSaveJsonContext.Default;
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
        var stageIds = cleared.Select(entry => entry is JsonValue value && value.TryGetValue<string>(out var id) ? id : null)
            .OfType<string>().ToHashSet(StringComparer.Ordinal);
        var entryId = SaveCardProgress.CrystalEntry(stageId);
        var badge = !stageIds.Any(id => SaveCardProgress.CrystalEntry(id) == entryId);
        if (!stageIds.Contains(stageId))
            cleared.Add((JsonNode?)JsonValue.Create(stageId));

        _UpdateCounts(state, best, prior, badge);
        return best;
    }

    private static void _RecordTreasures(JsonObject state, string stageId, IEnumerable<string> treasures)
    {
        var earned = treasures.Distinct(StringComparer.Ordinal).ToArray();
        if (earned.Length == NO_TOKENS)
            return;

        state[TREASURES] ??= new JsonObject();
        if (state[TREASURES] is not JsonObject journal)
            throw new InvalidDataException("Invalid treasure records in the save file.");

        journal[stageId] ??= new JsonArray();
        if (journal[stageId] is not JsonArray stage)
            throw new InvalidDataException("Invalid stage treasure records in the save file.");

        var prior = stage.OfType<JsonValue>().Select(value => value.TryGetValue<string>(out var id) ? id : null).OfType<string>();
        Array.ForEach(earned.Except(prior, StringComparer.Ordinal).ToArray(), id => stage.Add((JsonNode?)JsonValue.Create(id)));
    }

    private static void _UpdateCounts(JsonObject state, CrystalAdventureRecord best, CrystalAdventureRecord? prior, bool badge)
    {
        if (state[COUNTS] is not JsonObject counts)
            return;

        var tokens = Convert.ToInt32(best.RingToken && prior?.RingToken != true)
            + Convert.ToInt32(best.TimeToken && prior?.TimeToken != true);
        if (tokens == NO_TOKENS && !badge)
            return;

        var current = counts.Deserialize(EngineSaveJsonContext.Default.CrystalCompletion);
        var updated = current with
        {
            RingAndTimeTokens = checked(current.RingAndTimeTokens + tokens),
            Badges = checked(current.Badges + Convert.ToInt32(badge))
        };
        counts[nameof(CrystalCompletion.RingAndTimeTokens)] = JsonValue.Create(updated.RingAndTimeTokens);
        counts[nameof(CrystalCompletion.Badges)] = JsonValue.Create(updated.Badges);
        if (counts[SaveCardProgress.STORED_PERCENT] is not JsonValue stored || !stored.TryGetValue<int>(out var percent))
            return;

        var baseline = Math.Clamp(percent, current.Percent, MAX_PERCENT);
        counts[SaveCardProgress.STORED_PERCENT] = JsonValue.Create(Math.Min(MAX_PERCENT, baseline + (updated.Percent - current.Percent)));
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
