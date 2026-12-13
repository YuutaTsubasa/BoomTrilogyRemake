using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using Boom.Remake.Engine.Lyric;
using Boom.Remake.Player;
using Boom.Remake.Player.Lyric;

const int WIDTH = 1280, HEIGHT = 720, SUCCESS = 0, FAILURE = 1, ONE_HERO = 1;
const string CAPTURE_LEVEL = "capture-lyric-level", PLAY_LEVEL = "play-lyric-level";
const string SOUND_EVENT = "sound-event";
const string CAPTURE_LYRIC = "capture-lyric", PLAY_LYRIC = "play-lyric", LYRIC_TITLE = "Sonic Boom: Rise of Lyric", NO_MUSIC = "none";
args = BundledAssets.DefaultMenuArgs(args, PlayerFiles.Directory);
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

if (args is [CAPTURE_LEVEL, var levelBundle, var levelName, var pointText, var levelTicks, var levelPicture, .. var mode] && mode is [] or [LevelCapture.RUN])
{
    if (!LyricCapture.TryTicks(pointText, out var point) || !LyricCapture.TryTicks(levelTicks, out var steps))
    {
        Console.Error.WriteLine("Usage: Boom.Player capture-lyric-level <local.boomassets> <level> <save point> <ticks> <out.png> [run]");
        return FAILURE;
    }

    try
    {
        using var lyric = new LocalBundleReader(levelBundle);
        LevelCapture.Run(lyric, levelName, point, steps, mode is [LevelCapture.RUN], levelPicture);
        return SUCCESS;
    }
    catch (Exception error) when (error is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine(error.Message);
        return FAILURE;
    }
}

if (args is [PLAY_LEVEL, var playBundle, var playLevel, .. var playPoint] && playPoint.Length <= ONE_HERO)
{
    var arrival = LevelStage.LEVEL_START;
    if (playPoint is [var pointArgument] && !LyricCapture.TryTicks(pointArgument, out arrival))
    {
        Console.Error.WriteLine("Usage: Boom.Player play-lyric-level <local.boomassets> <level> [save point]");
        return FAILURE;
    }

    try
    {
        using var lyric = new LocalBundleReader(playBundle);
        using var window = new PlayWindow(LYRIC_TITLE, WIDTH, HEIGHT);
        var result = LevelWindow.Play(window, lyric, playLevel, arrival);
        Console.WriteLine($"Tick {result.Ticks}, {result.Level} after {result.LevelChanges} level changes, {result.Rings} rings: {result.End}.");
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
    if (args is [StaticSceneCapture.COMMAND, var stageBundle, var stagePicture, StaticSceneCapture.BUNDLED_PLANAR, var stageId]
        && !string.IsNullOrWhiteSpace(stageBundle) && StaticSceneCapture.IsOutput(stagePicture))
    {
        StaticSceneCapture.RunBundledStage(stageBundle, stageId, stagePicture);
        return SUCCESS;
    }

    if (args is [StaticSceneCapture.COMMAND, var planarBundle, var planarSceneId, var planarOutput, StaticSceneCapture.PLANAR, var stagePath]
        && !string.IsNullOrWhiteSpace(planarBundle) && !string.IsNullOrWhiteSpace(planarSceneId)
        && StaticSceneCapture.IsOutput(planarOutput) && !string.IsNullOrWhiteSpace(stagePath))
    {
        StaticSceneCapture.Run(planarBundle, planarSceneId, planarOutput, stagePath);
        return SUCCESS;
    }

    if (args is [StaticSceneCapture.COMMAND, ..])
    {
        if (args is not [_, var staticBundle, var staticId, var staticPicture]
            || string.IsNullOrWhiteSpace(staticBundle) || string.IsNullOrWhiteSpace(staticId) || !StaticSceneCapture.IsOutput(staticPicture))
        {
            Console.Error.WriteLine(StaticSceneCapture.USAGE);
            return FAILURE;
        }

        StaticSceneCapture.Run(staticBundle, staticId, staticPicture);
        return SUCCESS;
    }

    if (args is [PlanarReplay.COMMAND, ..])
        return PlanarReplay.Command(args, Console.Out, Console.Error);

    if (MenuCommands.Run(args, WIDTH, HEIGHT))
        return SUCCESS;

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
        Console.Error.WriteLine($"Usage: Boom.Player {MenuCommands.USAGE} | {OpeningCommands.CINEMA_USAGE} | {StaticSceneCapture.USAGE} | {PlanarReplay.USAGE} | <local.boomassets> <PNG asset ID> <WAV asset ID> | sound-event <local.boomassets> <PNG asset ID> <event ID>");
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
