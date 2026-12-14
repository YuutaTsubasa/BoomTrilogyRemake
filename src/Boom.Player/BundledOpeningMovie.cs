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

        var id = game + MOVIE;
        return PlayMovie(window, bundle, id, captionsId: bundle.Contains(id + CAPTIONS) ? id + CAPTIONS : null);
    }

    public static OpeningPlayback? PlayMovie(PlayWindow window, LocalBundleReader bundle, string movieId, int? audioTrack = null, string? captionsId = null)
    {
        using var movie = OpeningMovieFile.TryOpen(bundle, movieId);
        if (movie == null)
            return null;

        var cues = captionsId == null ? [] : _Captions(bundle, captionsId);
        var wave = movie.Audio(audioTrack);
        using var reader = movie.Video();
        var frames = new YuvMovieFrames(reader.Output);
        return window.Render(movieId, (_, renderer) =>
        {
            using var scene = new OpeningMovieScene(renderer, bundle, frames, cues.Length != FIRST);
            if (!frames.Next())
                throw new InvalidDataException("The movie contains no frames.");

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

        var captionsId = game + MOVIE + CAPTIONS;
        var cues = bundle.Contains(captionsId) ? _Captions(bundle, captionsId) : [];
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

    private static MovieCaption[] _Captions(LocalBundleReader bundle, string captionsId)
    {
        var cues = JsonSerializer.Deserialize<MovieCaption[]>(bundle.Read(captionsId), JSON);
        var allowUnnamed = bundle.AllowsUnnamedMovieCaptions(captionsId);
        if (cues == null || cues.Length == FIRST || cues.Any(cue => cue.StartMilliseconds < FIRST || cue.EndMilliseconds <= cue.StartMilliseconds
            || cue.ColorRgb > MAX_RGB || string.IsNullOrWhiteSpace(cue.Text)
            || string.IsNullOrWhiteSpace(cue.Speaker) && !(allowUnnamed && cue.Speaker == string.Empty)))
            throw new InvalidDataException($"Invalid bundled movie captions for {captionsId}.");

        return cues.OrderBy(cue => cue.StartMilliseconds).ToArray();
    }
}
