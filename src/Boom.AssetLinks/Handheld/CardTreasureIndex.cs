namespace Boom.Remake.Assets.Handheld;

internal static class CardTreasureIndex
{
    private const string LEVEL = "Level", PATH = "Path", LEVELS = "/Levels/", COLLISION = "/collision.dat", PACKAGE = "/All_Combined.asan.cooked";
    private const int COLLISION_HEADER = sizeof(int) * 2, EMPTY = 0;

    public static Dictionary<string, Dictionary<string, string>> Read(CardAssetReader card, IEnumerable<HandheldScriptNode> listing)
    {
        var levels = listing.SelectMany(root => root.Descendants()).Where(node => node.Kind == HandheldNameHash.Compute(LEVEL))
            .Select(node => node.Attribute(PATH)?.Text ?? throw new InvalidDataException("Missing stage path in the level list."))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
        var index = new Dictionary<string, Dictionary<string, string>>();
        Array.ForEach(levels.ToArray(), level =>
        {
            var root = LEVELS + level;
            bool playable;
            try { playable = card.Read(root + COLLISION, (_, length) => length > COLLISION_HEADER); }
            catch (FileNotFoundException) { return; }

            if (!playable)
                return;

            var items = card.Read(root + PACKAGE, AsanTreasureReader.Read);
            if (items.Count > EMPTY)
                index.Add(level, items);
        });
        return index;
    }
}
