using Boom.Remake.Assets;
using Boom.Remake.Display;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

public enum PlaybackEnd { Completed, Skipped, Closed }
public readonly record struct MediaPlayback(int Width, int Height, int QueuedFrames, PlaybackEnd End);

public readonly record struct SoundPlayback(int Width, int Height, long QueuedFrames, PlaybackEnd End);

public static unsafe class BundleMediaScreen
{
    private const int POLL_MS = 12, FIRST_TICK = 0, NEXT_TICK = 1;

    public static MediaPlayback Play(PlayWindow window, LocalBundleReader bundle, string pictureId, string soundId)
    {
        var picture = bundle.Read(pictureId);
        var audio = PcmWaveReader.Read(bundle.Read(soundId));
        var played = _Play(window, pictureId, picture, audio, PcmEventMode.Once);
        return new(played.Width, played.Height, checked((int)played.QueuedFrames), played.End);
    }

    public static SoundPlayback PlayEvent(PlayWindow window, LocalBundleReader bundle, string pictureId, string eventId)
    {
        if (!bundle.TryReadSoundEvent(eventId, out var sound))
            throw new FileNotFoundException($"Missing sound event {eventId}.");

        return _Play(window, pictureId, bundle.Read(pictureId), sound.Wave, sound.Event.Mode);
    }

    private static SoundPlayback _Play(PlayWindow window, string pictureId, byte[] picture, PcmWave wave, PcmEventMode mode) =>
        window.Render(pictureId, (_, renderer) =>
        {
            var texture = _Texture(renderer, picture);
            try { return _Show(window, renderer, texture, wave, mode); }
            finally { SDL_DestroyTexture(texture); }
        });

    private static SoundPlayback _Show(PlayWindow window, SDL_Renderer* renderer, SDL_Texture* texture, PcmWave wave, PcmEventMode mode)
    {
        float width, height;
        if (!SDL_GetTextureSize(texture, &width, &height)
            || !SDL_SetRenderLogicalPresentation(renderer, (int)width, (int)height, SDL_RendererLogicalPresentation.SDL_LOGICAL_PRESENTATION_LETTERBOX))
            throw new IOException(SDL_GetError());

        _Draw(renderer, texture);
        using var voice = new MediaVoice(wave, mode);
        var end = PlaybackEnd.Completed;
        Enumerable.InfiniteSequence(FIRST_TICK, NEXT_TICK).First(_ => Finished());
        return new((int)width, (int)height, voice.QueuedFrames, end);

        bool Finished()
        {
            if (voice.Finished())
                return true;

            SDL_Event evt;
            if (!SDL_WaitEventTimeout(&evt, POLL_MS))
                return false;

            var stop = _Stop(window, evt, renderer, texture);
            end = stop ?? end;
            return stop.HasValue;
        }
    }

    private static PlaybackEnd? _Stop(PlayWindow window, SDL_Event evt, SDL_Renderer* renderer, SDL_Texture* texture)
    {
        if (PlayWindow.Quit(evt, window))
            return PlaybackEnd.Closed;

        if (window.IsKeyPress(evt) && evt.key.scancode == SDL_Scancode.SDL_SCANCODE_ESCAPE)
            return PlaybackEnd.Skipped;

        if ((SDL_EventType)evt.type is SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED or SDL_EventType.SDL_EVENT_WINDOW_EXPOSED)
            _Draw(renderer, texture);
        return null;
    }

    private static void _Draw(SDL_Renderer* renderer, SDL_Texture* texture)
    {
        if (!SDL_SetRenderDrawColor(renderer, byte.MinValue, byte.MinValue, byte.MinValue, byte.MaxValue)
            || !SDL_RenderClear(renderer) || !SDL_RenderTexture(renderer, texture, null, null) || !SDL_RenderPresent(renderer))
            throw new IOException(SDL_GetError());
    }

    private static SDL_Texture* _Texture(SDL_Renderer* renderer, byte[] png)
    {
        fixed (byte* source = png)
        {
            var input = SDL_IOFromConstMem((nint)source, (nuint)png.Length);
            if (input == null)
                throw new IOException(SDL_GetError());

            var surface = SDL_LoadPNG_IO(input, true);
            if (surface == null)
                throw new IOException(SDL_GetError());

            try
            {
                var texture = SDL_CreateTextureFromSurface(renderer, surface);
                if (texture == null)
                    throw new IOException(SDL_GetError());

                return texture;
            }
            finally { SDL_DestroySurface(surface); }
        }
    }
}
