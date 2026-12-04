using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Engine;

namespace Boom.Remake.Player;

internal sealed class BundledSaveProgress
{
    private const string INDEX = ".campaign.treasures";
    private readonly Dictionary<string, Dictionary<string, Dictionary<string, string>>> _indices = [];

    public BundledSaveProgress(LocalBundleReader bundle)
    {
        Array.ForEach(MenuGame.ALL, game =>
        {
            var index = Optional<Dictionary<string, string>>(bundle, game.Id + INDEX);
            if (index != null)
                _indices.Add(game.SaveKey, index);
        });
    }

    public SaveCardProgress? Read(SaveSlotFiles slot) => SaveCardProgress.Read(slot, _indices.GetValueOrDefault(slot.GameKey));

    internal static Dictionary<string, T>? Optional<T>(LocalBundleReader bundle, string id) where T : class
    {
        try
        {
            if (!bundle.TryRead(id, out var bytes))
                return null;

            var values = JsonSerializer.Deserialize<Dictionary<string, T>>(bytes);
            return values?.Values.All(value => value != null) == true ? values : null;
        }
        catch (Exception error) when (error is JsonException or IOException or InvalidDataException)
        {
            return null;
        }
    }
}
