namespace Boom.Remake.Assets.Handheld;

internal static class CardLevelDirectory
{
    private const string LEVELS = "/Levels/", COLLISION = "/collision.dat";
    private const int HEADER = sizeof(int) * 2;

    public static HandheldLevelDirectory Read(CardAssetReader card, IEnumerable<HandheldScriptNode> levels) =>
        HandheldLevelDirectory.Read(levels, path => _HasCollision(card, path));

    private static bool _HasCollision(CardAssetReader card, string path)
    {
        try
        {
            return card.Read(LEVELS + path + COLLISION, (_, length) => length > HEADER);
        }
        catch (FileNotFoundException)
        {
            return false;
        }
    }
}
