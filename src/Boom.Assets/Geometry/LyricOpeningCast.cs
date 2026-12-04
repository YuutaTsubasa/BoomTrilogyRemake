namespace Boom.Remake.Assets;

public sealed class LyricOpeningCast(Func<string, byte[]> read)
{
    private const int EMPTY = 0;
    private const string SONIC = "Sonic", SWORDSMAN = "BrbCommando|Swordsman", ENEMY_NAME = "commando_swordsman";
    private const string SONIC_ID = "rol.model.sonic", SWORDSMAN_ID = "rol.model.commando-swordsman";
    private readonly Dictionary<string, LyricHeroAsset> _actors = new(StringComparer.Ordinal);

    public LyricHeroAsset Find(string actor)
    {
        var (name, id) = actor switch
        {
            SONIC => (SONIC, SONIC_ID),
            SWORDSMAN => (ENEMY_NAME, SWORDSMAN_ID),
            _ => throw new InvalidDataException($"Unknown Wii U opening actor: {actor}.")
        };
        if (_actors.TryGetValue(id, out var existing))
            return existing;

        if (LyricHeroAsset.Read(name, read(id)) is not { Clips: { Length: > EMPTY } } rig)
            throw new InvalidDataException($"Missing playable animation library for {actor}.");

        _actors.Add(id, rig);
        return rig;
    }
}
