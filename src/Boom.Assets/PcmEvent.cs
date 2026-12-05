using System.Text.Json;
using System.Text.Json.Serialization;

namespace Boom.Remake.Assets;

[method: JsonConstructor]
public readonly record struct PcmEvent(string WaveId, string Bank, string Sample, PcmEventMode Mode)
{
    private const string GLOBAL = "/Audio/Global.fev", MUSIC = "/Audio/Music.fev", SEGMENT = ".";
    private const char UNDERSCORE = '_';

    internal static void CheckRecipe(AssetLink link)
    {
        var waveId = link.Parameters.WaveId;
        if (link.Game == Game.Rol || link.Source is not (GLOBAL or MUSIC) || link.Format != AssetFormat.Json)
            throw new InvalidDataException("sound-event requires handheld Global.fev or Music.fev and JSON output.");

        var selector = link.Parameters.Selector;
        if (string.IsNullOrEmpty(selector) || !selector.All(c => char.IsAsciiLetterOrDigit(c) || c == UNDERSCORE))
            throw new InvalidDataException("sound-event requires an event selector.");

        if (waveId == null || AssetLink.IdError(waveId) != null || waveId == link.Id || !waveId.StartsWith(RecipeEnum<Game>.Name(link.Game) + SEGMENT, StringComparison.Ordinal))
            throw new InvalidDataException("waveId must identify a different asset in the same game.");
    }

    internal static PcmEvent Read(byte[] content, AssetLink link)
    {
        var item = JsonSerializer.Deserialize(ConvertedJson.Payload(content), AssetsJsonContext.CONFIGURED.NullablePcmEvent) ?? throw new InvalidDataException($"Missing sound event {link.Id}.");
        if (item.WaveId != link.Parameters.WaveId || !RecipePath.IsFileName(item.Bank) || !RecipePath.IsFileName(item.Sample))
            throw new InvalidDataException($"Sound event differs from its recipe or references invalid source names: {link.Id}.");

        return item;
    }

    internal void Write(Stream output) => JsonSerializer.Serialize(output, this, AssetsJsonContext.CONFIGURED.PcmEvent);
}

public readonly record struct BundledSoundEvent(PcmEvent Event, PcmWave Wave)
{
    public PcmPlayback Start() => PcmPlayback.FromEvent(Wave, Event.Mode);
}
