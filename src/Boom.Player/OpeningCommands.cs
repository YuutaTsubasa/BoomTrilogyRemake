using Boom.Remake.Assets;
using Boom.Remake.Display;
using SDL;

namespace Boom.Remake.Player;

internal static class OpeningCommands
{
    public const string CINEMA_USAGE = "cinema <bundle> <movie ID> [--audio-track <zero-based index>] [--captions <caption ID>]";
    private const string SHOW = "opening", PREVIEW = "opening-preview", CINEMA = "cinema";
    private const string AUDIO = "--audio-track", CAPTIONS = "--captions";
    private const int FIRST = 0;

    public static bool Run(string[] args, string title, int width, int height)
    {
        if (args is [CINEMA, ..])
            return _Cinema(args, title, width, height);

        if (args is [PREVIEW, var path, var game, var number, var output] && int.TryParse(number, out var frame) && frame >= FIRST)
        {
            using var assets = new LocalBundleReader(path);
            using var hidden = new PlayWindow(title, width, height, SDL_WindowFlags.SDL_WINDOW_HIDDEN);
            BundledOpeningMovie.Preview(hidden, assets, game, frame, output);
            return true;
        }

        if (args is [SHOW, var pack, var selected])
        {
            using var assets = new LocalBundleReader(pack);
            using var window = new PlayWindow(title, width, height);
            var playback = BundledOpeningMovie.Play(window, assets, selected) ?? throw new FileNotFoundException($"Missing opening movie for {selected}.");
            Report(selected, playback);
            return true;
        }

        if (args is [SHOW or PREVIEW, ..])
            throw new InvalidDataException("Usage: opening <bundle> <sc|fi> or opening-preview <bundle> <sc|fi> <frame> <output.png>.");

        return false;
    }

    private static bool _Cinema(string[] args, string title, int width, int height)
    {
        if (args is not [CINEMA, var path, var movieId, .. var options])
            throw new InvalidDataException(CINEMA_USAGE);

        int? audioTrack = null;
        string? captionsId = null;
        if (options is [AUDIO, var number, .. var remaining])
        {
            if (!int.TryParse(number, out var index) || index < FIRST)
                throw new InvalidDataException(CINEMA_USAGE);

            audioTrack = index;
            options = remaining;
        }

        if (options is [CAPTIONS, var id])
            captionsId = id;
        else if (options is not [])
            throw new InvalidDataException(CINEMA_USAGE);

        using var assets = new LocalBundleReader(path);
        using var window = new PlayWindow(title, width, height);
        var result = BundledOpeningMovie.PlayMovie(window, assets, movieId, audioTrack, captionsId)
            ?? throw new FileNotFoundException($"Missing movie for {movieId}.");
        Report(movieId, result);
        return true;
    }

    public static void Report(string id, OpeningPlayback playback) =>
        Console.WriteLine($"{id}: {playback.Frames} frames, {playback.Captions} captions, {playback.AudioFrames} PCM frames. {playback.End}.");
}
