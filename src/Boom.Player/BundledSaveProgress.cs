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
            if (!bundle.TryRead(game.Id + INDEX, out var bytes))
                return;

            var index = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(bytes);
            if (index is null || index.Values.Any(items => items == null))
                throw new InvalidDataException("Invalid bundled stage treasure index.");

            _indices.Add(game.SaveKey, index);
        });
    }

    public SaveCardProgress? Read(SaveSlotFiles slot) => SaveCardProgress.Read(slot, _indices.GetValueOrDefault(slot.GameKey));
}
