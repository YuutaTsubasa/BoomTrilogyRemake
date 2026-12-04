using System.Diagnostics;
using System.Text.Json;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

public sealed record OpeningPlayback(int Frames, int Captions, long AudioFrames, PlaybackEnd End);

public static unsafe class BundledOpeningMovie
{
    private const string ROL = "rol", SC = "sc", FI = "fi", MOVIE = ".movie.intro", CAPTIONS = ".captions.en", ENGLISH = "en";
    private static readonly Dictionary<string, string> VOICES = new(StringComparer.Ordinal)
        { ["en"] = "eng", ["fr"] = "fra", ["de"] = "deu", ["it"] = "ita", ["es"] = "spa" };
    private const int FIRST = 0, NEXT = 1, WAIT_MS = 8;
    private const uint MAX_RGB = 0xffffff;
    private static readonly JsonSerializerOptions JSON = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true };

    public static OpeningPlayback? Play(PlayWindow window, LocalBundleReader bundle, string game, string language = ENGLISH)
    {
        if (game is not (ROL or SC or FI) || !bundle.TryRead(game + MOVIE, out var bytes))
            return null;

        var cues = _Captions(bundle, game);
        using var movie = new OpeningMovieFile(bytes);
        using var reader = movie.Video();
        var frames = new YuvMovieFrames(reader.Output);
        var wave = movie.Audio(_Voice(game, language));
        return window.Render(game + MOVIE, (_, renderer) =>
        {
            using var scene = new OpeningMovieScene(renderer, bundle, frames, widescreen: game == ROL);
            if (!frames.Next())
                throw new InvalidDataException("The opening movie contains no frames.");

            using var sound = new MediaVoice(wave);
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
                if (type == SDL_EventType.SDL_EVENT_KEY_DOWN && !evt.key.repeat && evt.key.scancode is SDL_Scancode.SDL_SCANCODE_ESCAPE
                    or SDL_Scancode.SDL_SCANCODE_RETURN or SDL_Scancode.SDL_SCANCODE_SPACE)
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
        if (game is not (ROL or SC or FI))
            throw new InvalidDataException("Opening previews require rol, sc or fi.");

        var cues = _Captions(bundle, game);
        using var movie = new OpeningMovieFile(bundle.Read(game + MOVIE));
        using var reader = movie.Video();
        var frames = new YuvMovieFrames(reader.Output);
        if (frame == int.MaxValue || !Enumerable.Range(FIRST, frame + NEXT).All(_ => frames.Next()))
            throw new InvalidDataException("The requested preview frame is outside the movie.");

        window.Render(game + MOVIE, (_, renderer) =>
        {
            using var scene = new OpeningMovieScene(renderer, bundle, frames, widescreen: game == ROL);
            scene.Draw(frames, HandheldMovieCaptions.At(cues, TimeSpan.FromSeconds(frame * frames.Seconds)), png);
            return true;
        });
    }

    private static string? _Voice(string game, string language)
    {
        if (game == ROL && VOICES.TryGetValue(language, out var tag))
            return tag;

        return game != ROL && language == ENGLISH ? null : throw new InvalidDataException($"Unsupported opening voice {language} for {game}.");
    }

    private static MovieCaption[] _Captions(LocalBundleReader bundle, string game)
    {
        var cues = JsonSerializer.Deserialize<MovieCaption[]>(bundle.Read(game + MOVIE + CAPTIONS), JSON);
        if (cues == null || cues.Length == FIRST || cues.Any(cue => cue == null || cue.StartMilliseconds < FIRST || cue.EndMilliseconds <= cue.StartMilliseconds
            || cue.ColorRgb > MAX_RGB || string.IsNullOrWhiteSpace(cue.Text) || game != ROL && string.IsNullOrWhiteSpace(cue.Speaker)))
            throw new InvalidDataException("Invalid bundled opening movie captions.");

        return cues.OrderBy(cue => cue.StartMilliseconds).ToArray();
    }
}
