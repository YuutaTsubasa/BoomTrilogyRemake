using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Player;
using Boom.Remake.Player.Lyric;

const int WIDTH = 1280, HEIGHT = 720, SUCCESS = 0, FAILURE = 1;
const string CAPTURE_LYRIC = "capture-lyric", PLAY_LYRIC = "play-lyric", LYRIC_TITLE = "Sonic Boom: Rise of Lyric", NO_MUSIC = "none";
if (args is [CAPTURE_LYRIC, var bundlePath, var tickText, var picture])
{
    if (!LyricCapture.TryTicks(tickText, out var ticks))
    {
        Console.Error.WriteLine("Usage: Boom.Player capture-lyric <local.boomassets> <ticks, 0 or more> <out.png>");
        return FAILURE;
    }

    try
    {
        using var lyric = new LocalBundleReader(bundlePath);
        LyricCapture.Run(lyric, ticks, picture);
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

if (args is not [var path, var pictureId, var soundId])
{
    Console.Error.WriteLine("Usage: Boom.Player <local.boomassets> <PNG asset ID> <WAV asset ID>");
    return FAILURE;
}

try
{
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
