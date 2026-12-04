using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using Boom.Remake.Player;

const int WIDTH = 1280, HEIGHT = 720, SUCCESS = 0, FAILURE = 1;
const string MENU = "menu", TITLE = "Sonic Boom", APP_DIRECTORY = "BoomTriedRemake", SAVES = "saves";
const string PREVIEW = "menu-preview", PACKAGED_BUNDLE = "boom.boomassets", LEGACY_BUNDLE = "boom.assets.zip";
const int FIRST_SLOT = 1, FIRST_GAME = 0, COMMAND = 0;

try
{
    if (args is [])
    {
        var entry = Environment.GetCommandLineArgs()[COMMAND];
        var directory = Path.GetDirectoryName(Path.IsPathFullyQualified(entry) ? entry : Environment.ProcessPath) ?? AppContext.BaseDirectory;
        var packaged = Path.Combine(directory, PACKAGED_BUNDLE);
        var legacy = Path.Combine(directory, LEGACY_BUNDLE);
        args = [MENU, !File.Exists(packaged) && File.Exists(legacy) ? legacy : packaged];
    }

    if (args is [PREVIEW, var previewPath, var code, var pageName, var number, var png, .. var optional] && optional is [] or [_] or [_, _])
    {
        var game = Array.FindIndex(MenuGame.ALL, item => item.Id == code);
        if (game < FIRST_GAME || !Enum.TryParse<MenuPage>(pageName, ignoreCase: true, out var page) || page is not (MenuPage.Library or MenuPage.Title or MenuPage.Slots)
            || !int.TryParse(number, out var slot) || slot is < FIRST_SLOT or > TrilogyMenu.FILES)
            throw new InvalidDataException("Expected rol, sc or fi; library, title or slots; and a slot from 1 to 3.");

        var selected = new int[TrilogyMenu.GAMES];
        selected[game] = slot - FIRST_SLOT;
        using var library = new LocalBundleReader(previewPath);
        using var preview = new PlayWindow(TITLE, WIDTH, HEIGHT, SDL.SDL_WindowFlags.SDL_WINDOW_HIDDEN);
        var time = TimeSpan.Zero;
        if (optional is [_, var timestamp])
        {
            if (!int.TryParse(timestamp, out var milliseconds) || milliseconds < FIRST_GAME)
                throw new InvalidDataException("Expected a nonnegative preview time in milliseconds.");

            time = TimeSpan.FromMilliseconds(milliseconds);
        }
        BundledTrilogyMenu.Preview(preview, library, SaveDirectory(optional), new(game, selected, page), png, time);
        return SUCCESS;
    }

    if (args is [MENU, var menuPath, .. var rest] && rest is [] or [_])
    {
        using var library = new LocalBundleReader(menuPath);
        using var menuWindow = new PlayWindow(TITLE, WIDTH, HEIGHT);
        var directory = SaveDirectory(rest);
        var state = BundledTrilogyMenu.Run(menuWindow, library, directory);
        if (state.Page == MenuPage.Play)
        {
            var selected = MenuGame.ALL[state.Game];
            var file = selected.SaveName(state.Slot);
            if (!File.Exists(Path.Combine(directory, file)) && BundledOpeningMovie.Play(menuWindow, library, selected.Id) is {} opening)
            {
                OpeningCommands.Report(selected.Id, opening);
                if (opening.End == PlaybackEnd.Closed)
                    return SUCCESS;
            }
            Console.WriteLine($"Selected {selected.Name}, {file}.");
        }
        return SUCCESS;
    }

    if (OpeningCommands.Run(args, TITLE, WIDTH, HEIGHT))
        return SUCCESS;

    if (args is not [var path, var pictureId, var soundId])
    {
        Console.Error.WriteLine("Usage: Boom.Player menu <bundle> [save directory] | menu-preview <bundle> <game> <page> <slot> <output.png> [save directory [milliseconds]] | <bundle> <PNG asset ID> <WAV asset ID>");
        return FAILURE;
    }

    using var bundle = new LocalBundleReader(path);
    using var window = new PlayWindow(pictureId, WIDTH, HEIGHT);
    var result = BundleMediaScreen.Play(window, bundle, pictureId, soundId);
    Console.WriteLine($"{pictureId}: {result.Width}x{result.Height}. {soundId}: {result.QueuedFrames} PCM frames submitted. {result.End}.");
    return SUCCESS;
}
catch (Exception error) when (error is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(error.Message);
    return FAILURE;
}

static string SaveDirectory(string[] optional)
{
    if (optional.FirstOrDefault() is {} directory)
        return directory;

    var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
    if (!Path.IsPathFullyQualified(local))
        throw new IOException("Could not locate the per-user data directory.");

    return Path.Combine(local, APP_DIRECTORY, SAVES);
}
