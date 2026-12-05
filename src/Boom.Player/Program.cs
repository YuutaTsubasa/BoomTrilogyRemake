using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine.Lyric;
using Boom.Remake.Player;
using Boom.Remake.Player.Lyric;

const int WIDTH = 1280, HEIGHT = 720, SUCCESS = 0, FAILURE = 1, ONE_HERO = 1;
const string SOUND_EVENT = "sound-event";
const string CAPTURE_LYRIC = "capture-lyric", PLAY_LYRIC = "play-lyric", LYRIC_TITLE = "Sonic Boom: Rise of Lyric", NO_MUSIC = "none";
if (args is [CAPTURE_LYRIC, var bundlePath, var tickText, var picture, .. var heroText] && heroText.Length <= ONE_HERO)
{
    var hero = LyricHero.Sonic;
    if (!LyricCapture.TryTicks(tickText, out var ticks) || heroText is [var name] && !LyricCapture.TryHero(name, out hero))
    {
        Console.Error.WriteLine("Usage: Boom.Player capture-lyric <local.boomassets> <ticks, 0 or more> <out.png> [sonic|tails|knuckles|amy]");
        return FAILURE;
    }

    try
    {
        using var lyric = new LocalBundleReader(bundlePath);
        LyricCapture.Run(lyric, ticks, picture, hero);
        return SUCCESS;
    }
    catch (Exception error) when (error is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine(error.Message);
        return FAILURE;
    }
}

if (args is [PLAY_LYRIC, var lyricPath])
{
    try
    {
        using var lyric = new LocalBundleReader(lyricPath);
        using var window = new PlayWindow(LYRIC_TITLE, WIDTH, HEIGHT);
        var result = LyricWindow.Play(window, lyric);
        Console.WriteLine($"Tick {result.Ticks}, {result.Phase}: {result.End}. Music: {result.Music ?? NO_MUSIC}.");
        if (result.AudioError is string audio)
            Console.Error.WriteLine($"Music was silent because the audio device failed: {audio}");
        return SUCCESS;
    }
    catch (Exception error) when (error is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine(error.Message);
        return FAILURE;
    }
}

try
{
    const string MENU = "menu", APP_DIRECTORY = "BoomTriedRemake", SAVES = "saves";
    if (args is [MENU, var menuPath, .. var options] && options is [] or [_])
    {
        using var library = new LocalBundleReader(menuPath);
        using var picker = new PlayWindow(CheckpointMenu.TITLE, WIDTH, HEIGHT);
        var directory = options.FirstOrDefault() ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), APP_DIRECTORY, SAVES);
        if (CheckpointMenu.Run(picker, library, directory) is {} selection)
            Console.WriteLine($"Selected {selection.Game}, file {selection.FileNumber}.");
        return SUCCESS;
    }

    if (args is [SOUND_EVENT, var eventPath, var eventPicture, var eventId])
    {
        using var assets = new LocalBundleReader(eventPath);
        using var playerWindow = new PlayWindow(eventPicture, WIDTH, HEIGHT);
        var played = BundleMediaScreen.PlayEvent(playerWindow, assets, eventPicture, eventId);
        Console.WriteLine($"{eventId}: {played.QueuedFrames} PCM frames submitted. {played.End}.");
        return SUCCESS;
    }

    if (args is not [var path, var pictureId, var soundId])
    {
        Console.Error.WriteLine("Usage: Boom.Player menu <local.boomassets> [save directory] | <local.boomassets> <PNG asset ID> <WAV asset ID> | sound-event <local.boomassets> <PNG asset ID> <event ID>");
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
