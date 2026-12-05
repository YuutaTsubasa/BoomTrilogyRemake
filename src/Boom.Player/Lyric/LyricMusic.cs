namespace Boom.Remake.Player.Lyric;

public static class LyricMusic
{
    public const string OPENING_CHASE = "Sounds:music_level_01:L01_01_GP_OpeningChase", COMBAT_INTRO = "Sounds:music_level_01:L01_03_GP_CombatIntro";
    public const string DISCOVERED_PATH = "Sounds:music_level_01:L01_05_GP_DiscoveredPath";
    public const string RECIPE_PREFIX = "rol.music.lyrics-tomb.";
    private const string CHASE_ID = RECIPE_PREFIX + "opening-chase", COMBAT_ID = RECIPE_PREFIX + "combat-intro";
    private const string PATH_ID = RECIPE_PREFIX + "discovered-path";

    public static IReadOnlyDictionary<string, string> Tracks { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [OPENING_CHASE] = CHASE_ID,
        [COMBAT_INTRO] = COMBAT_ID,
        [DISCOVERED_PATH] = PATH_ID
    };
}
