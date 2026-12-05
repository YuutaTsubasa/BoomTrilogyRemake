namespace Boom.Remake.Player;

internal readonly record struct MenuGame(string Id, string Name, string SaveKey, string FilesId, bool HasCardAtlas = false)
{
    public static readonly MenuGame[] ALL =
    [
        new("rol", "Rise of Lyric", "lyric", "rol.title.save-slot-atlas", true),
        new("sc", "Shattered Crystal", "crystal", "sc.menu.files"),
        new("fi", "Fire & Ice", "fire-ice", "fi.menu.files")
    ];
}
