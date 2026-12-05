using System.Diagnostics;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class OpeningMovieRun(PlayWindow window, MenuGamepads pads, OpeningMovieScene scene, IMovieSource reader, YuvMovieFrames frames,
    IReadOnlyList<MovieCaption> cues, MediaVoice? sound)
{
    private const int WAIT_MS = 8;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly HashSet<MovieCaption> _spoken = [];
    private bool _movieDone;

    public int Shown { get; private set; }
    public int Spoken => _spoken.Count;
    public PlaybackEnd Ended { get; private set; } = PlaybackEnd.Completed;

    public bool Finished()
    {
        var audioDone = sound?.Finished() ?? true;
        if (!_movieDone && _clock.Elapsed.TotalSeconds >= Shown * frames.Seconds)
            _Advance();
        if (audioDone && _movieDone)
            return true;

        SDL_Event evt;
        if (!SDL_WaitEventTimeout(&evt, WAIT_MS))
            return false;

        Ended = _End(evt) ?? Ended;
        return Ended != PlaybackEnd.Completed;
    }

    public void DrawFrame()
    {
        var cue = HandheldMovieCaptions.At(cues, TimeSpan.FromSeconds(Shown * frames.Seconds));
        if (cue is {} line)
            _spoken.Add(line);
        scene.Draw(frames, cue);
        Shown++;
    }

    private void _Advance()
    {
        _movieDone = !frames.Next();
        if (_movieDone)
            reader.Finish();
        else
            DrawFrame();
    }

    private PlaybackEnd? _End(SDL_Event evt)
    {
        var closed = (SDL_EventType)evt.type == SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED && evt.window.windowID == SDL_GetWindowID(window.Handle);
        var skipped = pads.Read(evt) is MenuInput.Confirm or MenuInput.Back || window.IsKeyPress(evt) && evt.key.scancode is SDL_Scancode.SDL_SCANCODE_ESCAPE
            or SDL_Scancode.SDL_SCANCODE_RETURN or SDL_Scancode.SDL_SCANCODE_SPACE;
        if (skipped)
            return PlaybackEnd.Skipped;

        return PlayWindow.Quit(evt, window) || closed ? PlaybackEnd.Closed : null;
    }
}
