using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Player;

const int WIDTH = 1280, HEIGHT = 720, SUCCESS = 0, FAILURE = 1;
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
