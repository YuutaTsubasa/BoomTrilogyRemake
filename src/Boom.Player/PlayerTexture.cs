using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class PlayerTexture : IDisposable
{
    public SDL_Texture* Handle { get; private set; }
    public int Width { get; }
    public int Height { get; }

    public PlayerTexture(SDL_Renderer* renderer, int width, int height)
    {
        Width = width;
        Height = height;
        Handle = SDL_CreateTexture(renderer, SDL_PixelFormat.SDL_PIXELFORMAT_NV12, SDL_TextureAccess.SDL_TEXTUREACCESS_STREAMING, width, height);
        if (Handle == null)
            throw new IOException(SDL_GetError());
    }

    public PlayerTexture(SDL_Renderer* renderer, byte[] png)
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
                Width = surface->w;
                Height = surface->h;
                Handle = SDL_CreateTextureFromSurface(renderer, surface);
                if (Handle == null)
                    throw new IOException(SDL_GetError());
            }
            finally { SDL_DestroySurface(surface); }
        }
    }

    public void Draw(SDL_Renderer* renderer, SDL_FRect target, SDL_FRect? source = null)
    {
        var region = source.GetValueOrDefault();
        if (!SDL_RenderTexture(renderer, Handle, source.HasValue ? &region : null, &target))
            throw new IOException(SDL_GetError());
    }

    public void Dispose()
    {
        if (Handle == null)
            return;

        SDL_DestroyTexture(Handle);
        Handle = null;
    }
}
