using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Engine;

namespace Boom.Remake.Player;

internal sealed class BundledSaveProgress
{
    private const string INDEX = ".campaign.treasures";
    private const string LYRIC = "lyric", LOCATIONS = "rol.campaign.locations.en", OBJECTIVES = "rol.campaign.objectives";
    private const string FIRE = "fire-ice", TARGETS = "fi.campaign.targets";
    private static readonly JsonSerializerOptions JSON = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly Dictionary<string, string>? _locations;
    private readonly Dictionary<string, int>? _objectives;
    private readonly Dictionary<string, FireIceLevelTargets>? _targets;
    private readonly Dictionary<string, Dictionary<string, Dictionary<string, string>>> _indices = [];

    public BundledSaveProgress(LocalBundleReader bundle)
    {
        _locations = Optional<string>(bundle, LOCATIONS);
        _objectives = Optional<int>(bundle, OBJECTIVES);
        var targets = Optional<FireIceLevelTargets>(bundle, TARGETS);
        _targets = targets != null && FireIcePerfectCredit.CompleteTable(targets.Keys) ? targets : null;
        Array.ForEach(MenuGame.ALL, game =>
        {
            var index = Optional<Dictionary<string, string>>(bundle, game.Id + INDEX);
            if (index != null)
                _indices.Add(game.SaveKey, index);
        });
    }

    public SaveCardProgress? Read(SaveSlotFiles slot)
    {
        if (slot.GameKey != LYRIC)
        {
            var index = _indices.GetValueOrDefault(slot.GameKey);
            return slot.GameKey == FIRE && index != null && _targets != null
                ? SaveCardProgress.Read(slot, index, level => FireIcePerfectCredit.Goal(level, Target, index.GetValueOrDefault(level)?.Values ?? Enumerable.Empty<string>()))
                : SaveCardProgress.Read(slot, index);
        }

        var progress = LyricSaveCard.Read(slot, () => _objectives);
        if (progress is { Level: {} level } card && _locations?.GetValueOrDefault(level) is {} name && !string.IsNullOrWhiteSpace(name))
            return card with { Level = name, ShowLocation = card.Percent.HasValue };

        return progress;

        (uint, float)? Target(string level) => _targets != null && _targets.TryGetValue(level, out var target)
            ? (target.Rings, target.Seconds) : null;
    }

    internal static Dictionary<string, T>? Optional<T>(LocalBundleReader bundle, string id)
    {
        try
        {
            if (!bundle.TryRead(id, out var bytes))
                return null;

            var values = JsonSerializer.Deserialize<Dictionary<string, T>>(bytes, JSON);
            return values?.Values.All(value => value is not null) == true ? values : null;
        }
        catch (Exception error) when (error is JsonException or IOException or InvalidDataException)
        {
            return null;
        }
    }
}
