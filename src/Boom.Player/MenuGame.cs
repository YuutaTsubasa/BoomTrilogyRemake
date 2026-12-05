namespace Boom.Remake.Player;

internal readonly record struct MenuGame(string Id, string Name, string SaveKey, string FilesId, bool HasCardAtlas = false)
{
    public const string CRYSTAL = "sc";
    private const int FIRST_NUMBER = 1, FIRST_INDEX = 0;
    private const string JSON = ".json", SEPARATOR = "-";
    public static readonly MenuGame[] ALL =
    [
        new("rol", "Rise of Lyric", "lyric", "rol.title.save-slot-atlas", true),
        new(CRYSTAL, "Shattered Crystal", "crystal", "sc.menu.files"),
        new("fi", "Fire & Ice", "fire-ice", "fi.menu.files")
    ];

    public string SaveName(int slot) => (slot == FIRST_INDEX ? SaveKey : SaveKey + SEPARATOR + (slot + FIRST_NUMBER)) + JSON;
}
