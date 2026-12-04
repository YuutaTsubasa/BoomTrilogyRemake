using System.Diagnostics;
using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

public sealed record OpeningPlayback(int Frames, int Captions, long AudioFrames, PlaybackEnd End);

public static unsafe class BundledOpeningMovie
{
    private const string SC = "sc", FI = "fi", MOVIE = ".movie.intro", CAPTIONS = ".captions.en";
    private const int FIRST = 0, NEXT = 1, WAIT_MS = 8;
    private const uint MAX_RGB = 0xffffff;
    private static readonly JsonSerializerOptions JSON = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true };

    public static OpeningPlayback? Play(PlayWindow window, LocalBundleReader bundle, string game)
    {
        if (game is not (SC or FI) || !bundle.TryRead(game + MOVIE, out var bytes))
            return null;

        var cues = _Captions(bundle, game);
        using var movie = new OpeningMovieFile(bytes);
        using var reader = movie.Video();
        var frames = new YuvMovieFrames(reader.Output);
        var wave = movie.Audio();
        return window.Render(game + MOVIE, (_, renderer) =>
        {
            using var scene = new OpeningMovieScene(renderer, bundle, frames, cues.Length != FIRST);
            if (!frames.Next())
                throw new InvalidDataException("The opening movie contains no frames.");

            using var sound = new MediaVoice(wave);
            using var pads = new MenuGamepads(window.Handle);
            var clock = Stopwatch.StartNew();
            var shown = FIRST;
            var spoken = new HashSet<MovieCaption>();
            var ended = PlaybackEnd.Completed;
            var movieDone = false;
            DrawFrame();
            Enumerable.InfiniteSequence(FIRST, NEXT).First(_ => Finished());
            return new OpeningPlayback(shown, spoken.Count, sound.QueuedFrames, ended);

            bool Finished()
            {
                var audioDone = sound.Finished();
                if (!movieDone && clock.Elapsed.TotalSeconds >= shown * frames.Seconds)
                {
                    movieDone = !frames.Next();
                    if (movieDone)
                        reader.Finish();
                    else
                        DrawFrame();
                }
                if (audioDone && movieDone)
                    return true;

                SDL_Event evt;
                if (!SDL_WaitEventTimeout(&evt, WAIT_MS))
                    return false;

                var type = (SDL_EventType)evt.type;
                if (PlayWindow.Quit(evt, window) || type == SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED && evt.window.windowID == SDL_GetWindowID(window.Handle))
                    ended = PlaybackEnd.Closed;
                if (pads.Read(evt) is MenuInput.Confirm or MenuInput.Back || type == SDL_EventType.SDL_EVENT_KEY_DOWN && !evt.key.repeat
                    && evt.key.scancode is SDL_Scancode.SDL_SCANCODE_ESCAPE or SDL_Scancode.SDL_SCANCODE_RETURN or SDL_Scancode.SDL_SCANCODE_SPACE)
                    ended = PlaybackEnd.Skipped;
                return ended != PlaybackEnd.Completed;
            }

            void DrawFrame()
            {
                var cue = HandheldMovieCaptions.At(cues, TimeSpan.FromSeconds(shown * frames.Seconds));
                if (cue != null)
                    spoken.Add(cue);
                scene.Draw(frames, cue);
                shown++;
            }
        });
    }

    public static void Preview(PlayWindow window, LocalBundleReader bundle, string game, int frame, string png)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        if (game is not (SC or FI))
            throw new InvalidDataException("Opening previews require sc or fi.");

        var cues = _Captions(bundle, game);
        using var movie = new OpeningMovieFile(bundle.Read(game + MOVIE));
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
        if (cues == null || cues.Length == FIRST || cues.Any(cue => cue == null || cue.StartMilliseconds < FIRST || cue.EndMilliseconds <= cue.StartMilliseconds
            || cue.ColorRgb > MAX_RGB || string.IsNullOrWhiteSpace(cue.Text) || string.IsNullOrWhiteSpace(cue.Speaker)))
            throw new InvalidDataException("Invalid bundled opening movie captions.");

        return cues.OrderBy(cue => cue.StartMilliseconds).ToArray();
    }
}
