using System.Globalization;

namespace Boom.Remake.Assets;

internal static class ToyModelRecipe
{
    private const string ROOT = "/Levels/Frontend/Toys/", REGION = "JP/", FILE = "/All_Combined.asan.cooked", PREFIX = "Toy";
    private const int DIGITS = 2, FIRST = 1, LAST = 61;

    public static string Name(AssetLink link)
    {
        if (link.Game != Game.Sc || link.Format != AssetFormat.Glb || link.Parameters != new ImportOptions()
            || link.Source.Length < ROOT.Length + PREFIX.Length + DIGITS + FILE.Length
            || !link.Source.StartsWith(ROOT, StringComparison.Ordinal) || !link.Source.EndsWith(FILE, StringComparison.Ordinal))
            throw new InvalidDataException("Toy models require a Shattered Crystal toy archive and GLB output.");

        var folder = link.Source[ROOT.Length..^FILE.Length];
        var name = folder.StartsWith(REGION, StringComparison.Ordinal) ? folder[REGION.Length..] : folder;
        if (name.Length != PREFIX.Length + DIGITS || !name.StartsWith(PREFIX, StringComparison.Ordinal)
            || !int.TryParse(name.AsSpan(PREFIX.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var toy) || toy is < FIRST or > LAST)
            throw new InvalidDataException("Unrecognized Shattered Crystal toy archive.");

        return name;
    }
}
