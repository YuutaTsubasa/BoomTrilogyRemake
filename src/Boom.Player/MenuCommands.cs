using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;

namespace Boom.Remake.Player;

internal static class MenuCommands
{
    private const string MENU = "menu", PREVIEW = "menu-preview", TITLE = "Sonic Boom";
    private const string PACKAGED_BUNDLE = "boom.boomassets", LEGACY_BUNDLE = "boom.assets.zip";
    private const int FIRST_SLOT = 1, FIRST_GAME = 0;

    public static string[] WithDefaultBundle(string[] args)
    {
        if (args is not [])
            return args;

        var packaged = Path.Combine(PlayerFiles.Directory, PACKAGED_BUNDLE);
        var legacy = Path.Combine(PlayerFiles.Directory, LEGACY_BUNDLE);
        return [MENU, !File.Exists(packaged) && File.Exists(legacy) ? legacy : packaged];
    }

    public static bool Run(string[] args, int width, int height) => args switch
    {
        [PREVIEW, var path, var code, var page, var number, var png, .. var optional] when optional is [] or [_] or [_, _] =>
            _Preview(path, code, page, number, png, optional, width, height),
        [MENU, var path, .. var rest] when rest is [] or [_] => _Menu(path, rest, width, height),
        _ => OpeningCommands.Run(args, TITLE, width, height)
    };

    public const string USAGE =
        "menu [<bundle> [save directory]] | menu-preview <bundle> <rol|sc|fi> <library|title|slots> <slot 1-3> <output.png> [save directory [milliseconds]]";

    private static bool _Menu(string path, string[] rest, int width, int height)
    {
        using var library = new LocalBundleReader(path);
        using var window = new PlayWindow(TITLE, width, height);
        var directory = _SaveDirectory(rest);
        var state = BundledTrilogyMenu.Run(window, library, directory);
        if (state.Page != MenuPage.Play)
            return true;

        var selected = MenuGame.ALL[state.Game];
        var slot = new SaveSlotFiles(directory, selected.SaveKey, state.Slot);
        if (!slot.Occupied && BundledOpeningMovie.Play(window, library, selected.Id) is {} opening)
        {
            OpeningCommands.Report(selected.Id, opening);
            if (opening.End == PlaybackEnd.Closed)
                return true;
        }

        Console.WriteLine($"Selected {selected.Name}, file {state.Slot + FIRST_SLOT}.");
        return true;
    }

    private static bool _Preview(string path, string code, string pageName, string number, string png, string[] optional, int width, int height)
    {
        var game = Array.FindIndex(MenuGame.ALL, item => item.Id == code);
        if (game < FIRST_GAME || !Enum.TryParse<MenuPage>(pageName, ignoreCase: true, out var page) || page is not (MenuPage.Library or MenuPage.Title or MenuPage.Slots)
            || !int.TryParse(number, out var slot) || slot is < FIRST_SLOT or > TrilogyMenu.FILES)
            throw new InvalidDataException("Expected rol, sc or fi; library, title or slots; and a slot from 1 to 3.");

        var selected = new int[TrilogyMenu.GAMES];
        selected[game] = slot - FIRST_SLOT;
        using var library = new LocalBundleReader(path);
        using var preview = new PlayWindow(TITLE, width, height, SDL.SDL_WindowFlags.SDL_WINDOW_HIDDEN);
        BundledTrilogyMenu.Preview(preview, library, _SaveDirectory(optional), new(game, selected, page), png, _Time(optional));
        return true;
    }

    private static TimeSpan _Time(string[] optional)
    {
        if (optional is not [_, var timestamp])
            return TimeSpan.Zero;

        if (!int.TryParse(timestamp, out var milliseconds) || milliseconds < FIRST_GAME)
            throw new InvalidDataException("Expected a nonnegative preview time in milliseconds.");

        return TimeSpan.FromMilliseconds(milliseconds);
    }

    private static string _SaveDirectory(string[] optional) =>
        optional.FirstOrDefault() ?? TrilogySaveDirectory.Open(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
}
