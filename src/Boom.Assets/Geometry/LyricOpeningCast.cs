namespace Boom.Remake.Assets;

public sealed class LyricOpeningCast(Func<string, byte[]> read)
{
    private const int EMPTY = 0;
    private const string SONIC = "Sonic", TAILS = "Tails", KNUCKLES = "Knuckles", AMY = "Amy", SWORDSMAN = "BrbCommando|Swordsman", ENEMY_NAME = "commando_swordsman";
    private const string SONIC_ID = "rol.model.sonic", TAILS_ID = "rol.model.tails", KNUCKLES_ID = "rol.model.knuckles", AMY_ID = "rol.model.amy";
    private const string SWORDSMAN_ID = "rol.model.commando-swordsman";
    private readonly Dictionary<string, LyricHeroAsset> _actors = new(StringComparer.Ordinal);

    public static string Id(string actor) => _Actor(actor).Id;

    public LyricHeroAsset Find(string actor)
    {
        var (name, id) = _Actor(actor);
        if (_actors.TryGetValue(id, out var existing))
            return existing;

        if (LyricHeroAsset.Read(name, read(id)) is not { Clips: { Length: > EMPTY } } rig)
            throw new InvalidDataException($"Missing playable animation library for {actor}.");

        _actors.Add(id, rig);
        return rig;
    }

    private static (string Name, string Id) _Actor(string actor) => actor switch
        {
            SONIC => (SONIC, SONIC_ID),
            TAILS => (TAILS, TAILS_ID),
            KNUCKLES => (KNUCKLES, KNUCKLES_ID),
            AMY => (AMY, AMY_ID),
            SWORDSMAN => (ENEMY_NAME, SWORDSMAN_ID),
            _ => throw new InvalidDataException($"Unknown Wii U opening actor: {actor}.")
        };
}
