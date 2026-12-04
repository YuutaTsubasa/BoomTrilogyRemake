using Boom.Remake.Assets;
using Boom.Remake.Display;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

public enum PlaybackEnd { Completed, Skipped, Closed }
public readonly record struct MediaPlayback(int Width, int Height, int QueuedFrames, PlaybackEnd End);

public static unsafe class BundleMediaScreen
{
    private const int POLL_MS = 12, FIRST_TICK = 0, NEXT_TICK = 1;

    public static MediaPlayback Play(PlayWindow window, LocalBundleReader bundle, string pictureId, string soundId)
    {
        var picture = bundle.Read(pictureId);
        var audio = PcmWaveReader.Read(bundle.Read(soundId));
        return window.Render(pictureId, (_, renderer) =>
        {
            var texture = _Texture(renderer, picture);
            try { return _Show(window, renderer, texture, audio); }
            finally { SDL_DestroyTexture(texture); }
        });
    }

    private static MediaPlayback _Show(PlayWindow window, SDL_Renderer* renderer, SDL_Texture* texture, PcmWave wave)
    {
        float width, height;
        if (!SDL_GetTextureSize(texture, &width, &height)
            || !SDL_SetRenderLogicalPresentation(renderer, (int)width, (int)height, SDL_RendererLogicalPresentation.SDL_LOGICAL_PRESENTATION_LETTERBOX))
            throw new IOException(SDL_GetError());

        Draw();
        using var voice = new MediaVoice(wave);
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

            var type = (SDL_EventType)evt.type;
            if (PlayWindow.Quit(evt, window) || type == SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED && evt.window.windowID == SDL_GetWindowID(window.Handle))
            {
                end = PlaybackEnd.Closed;
                return true;
            }

            if (type == SDL_EventType.SDL_EVENT_KEY_DOWN && evt.key.scancode == SDL_Scancode.SDL_SCANCODE_ESCAPE)
            {
                end = PlaybackEnd.Skipped;
                return true;
            }

            if (type is SDL_EventType.SDL_EVENT_WINDOW_PIXEL_SIZE_CHANGED or SDL_EventType.SDL_EVENT_WINDOW_EXPOSED)
                Draw();
            return false;
        }

        void Draw()
        {
            if (!SDL_SetRenderDrawColor(renderer, byte.MinValue, byte.MinValue, byte.MinValue, byte.MaxValue)
                || !SDL_RenderClear(renderer) || !SDL_RenderTexture(renderer, texture, null, null) || !SDL_RenderPresent(renderer))
                throw new IOException(SDL_GetError());
        }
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
