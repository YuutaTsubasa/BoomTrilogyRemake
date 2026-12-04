using Boom.Remake.Assets;
using Boom.Remake.Display;
using SDL;

namespace Boom.Remake.Player;

internal static class OpeningCommands
{
    private const string SHOW = "opening", PREVIEW = "opening-preview";
    private const int FIRST = 0, SINGLE = 1;
    private const string ENGLISH = "en";

    public static bool Run(string[] args, string title, int width, int height)
    {
        if (args is [PREVIEW, var path, var game, var number, var output] && int.TryParse(number, out var frame) && frame >= FIRST)
        {
            using var assets = new LocalBundleReader(path);
            using var hidden = new PlayWindow(title, width, height, SDL_WindowFlags.SDL_WINDOW_HIDDEN);
            BundledOpeningMovie.Preview(hidden, assets, game, frame, output);
            return true;
        }

        if (args is [SHOW, var pack, var selected, ..var voice] && voice.Length <= SINGLE)
        {
            using var assets = new LocalBundleReader(pack);
            using var window = new PlayWindow(title, width, height);
            var playback = BundledOpeningMovie.Play(window, assets, selected, voice.FirstOrDefault() ?? ENGLISH) ?? throw new FileNotFoundException($"Missing opening movie for {selected}.");
            Report(selected, playback);
            return true;
        }

        if (args is [SHOW or PREVIEW, ..])
            throw new InvalidDataException("Usage: opening <bundle> <rol|sc|fi> [Wii U voice en|fr|de|it|es] or opening-preview <bundle> <rol|sc|fi> <frame> <output.png>.");

        return false;
    }

    public static void Report(string game, OpeningPlayback playback) =>
        Console.WriteLine($"{game}: {playback.Frames} frames, {playback.Captions} captions, {playback.AudioFrames} PCM frames. {playback.End}.");
}
