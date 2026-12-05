using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

public readonly record struct OpeningPlayback(int Frames, int Captions, long AudioFrames, PlaybackEnd End);

public static unsafe class BundledOpeningMovie
{
    private const string SC = "sc", FI = "fi", MOVIE = ".movie.intro", CAPTIONS = ".captions.en";
    private const int FIRST = 0, NEXT = 1, WAIT_MS = 8;
    private const uint MAX_RGB = 0xffffff;
    private static readonly JsonSerializerOptions JSON = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true };

    public static OpeningPlayback? Play(PlayWindow window, LocalBundleReader bundle, string game)
    {
        if (game is not (SC or FI))
            return null;

        using var movie = OpeningMovieFile.TryOpen(bundle, game + MOVIE);
        if (movie == null)
            return null;

        var cues = _Captions(bundle, game);
        using var reader = movie.Video();
        var frames = new YuvMovieFrames(reader.Output);
        var wave = movie.Audio();
        return window.Render(game + MOVIE, (_, renderer) =>
        {
            using var scene = new OpeningMovieScene(renderer, bundle, frames, cues.Length != FIRST);
            if (!frames.Next())
                throw new InvalidDataException("The opening movie contains no frames.");

            using var sound = wave is {} audio ? MediaVoice.OpenOptional(audio) : null;
            using var pads = new MenuGamepads(window.Handle);
            var run = new OpeningMovieRun(window, pads, scene, reader, frames, cues, sound);
            run.DrawFrame();
            Enumerable.InfiniteSequence(FIRST, NEXT).First(_ => run.Finished());
            return new OpeningPlayback(run.Shown, run.Spoken, sound?.QueuedFrames ?? FIRST, run.Ended);
        });
    }

    public static void Preview(PlayWindow window, LocalBundleReader bundle, string game, int frame, string png)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        if (game is not (SC or FI))
            throw new InvalidDataException("Opening previews require sc or fi.");

        var cues = _Captions(bundle, game);
        using var movie = OpeningMovieFile.TryOpen(bundle, game + MOVIE) ?? throw new FileNotFoundException($"Missing opening movie for {game}.");
        using var reader = movie.Video();
        var frames = new YuvMovieFrames(reader.Output);
        if (frame == int.MaxValue || !Enumerable.Range(FIRST, frame + NEXT).All(_ => frames.Next()))
            throw new InvalidDataException("The requested preview frame is outside the movie.");

        window.Render(game + MOVIE, (_, renderer) =>
        {
            using var scene = new OpeningMovieScene(renderer, bundle, frames, cues.Length != FIRST);
            scene.Draw(frames, HandheldMovieCaptions.At(cues, TimeSpan.FromSeconds(frame * frames.Seconds)), png);
            return true;
        });
    }

    private static MovieCaption[] _Captions(LocalBundleReader bundle, string game)
    {
        if (!bundle.TryRead(game + MOVIE + CAPTIONS, out var bytes))
            return [];

        var cues = JsonSerializer.Deserialize<MovieCaption[]>(bytes, JSON);
        if (cues == null || cues.Length == FIRST || cues.Any(cue => cue.StartMilliseconds < FIRST || cue.EndMilliseconds <= cue.StartMilliseconds
            || cue.ColorRgb > MAX_RGB || string.IsNullOrWhiteSpace(cue.Text) || string.IsNullOrWhiteSpace(cue.Speaker)))
            throw new InvalidDataException("Invalid bundled opening movie captions.");

        return cues.OrderBy(cue => cue.StartMilliseconds).ToArray();
    }
}
