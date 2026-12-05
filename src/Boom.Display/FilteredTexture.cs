using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Display;

public static unsafe class FilteredTexture
{
    private static readonly SDL_PixelFormat RGBA = BitConverter.IsLittleEndian
        ? SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888 : SDL_PixelFormat.SDL_PIXELFORMAT_RGBA8888;

    public static SDL_Texture* Create(SDL_Renderer* renderer, SDL_Surface* source)
    {
        var rgba = SDL_ConvertSurface(source, RGBA);
        if (rgba == null)
            throw new IOException(SDL_GetError());

        try
        {
            if (!SDL_PremultiplySurfaceAlpha(rgba, false))
                throw new IOException(SDL_GetError());

            var texture = _Upload(renderer, rgba);
            if (SDL_SetTextureBlendMode(texture, SDL_BlendMode.SDL_BLENDMODE_BLEND_PREMULTIPLIED))
                return texture;

            SDL_DestroyTexture(texture);
            return _Upload(renderer, source);
        }
        finally { SDL_DestroySurface(rgba); }
    }

    private static SDL_Texture* _Upload(SDL_Renderer* renderer, SDL_Surface* surface)
    {
        var texture = SDL_CreateTextureFromSurface(renderer, surface);
        if (texture == null)
            throw new IOException(SDL_GetError());

        if (!SDL_SetTextureScaleMode(texture, SDL_ScaleMode.SDL_SCALEMODE_LINEAR))
        {
            var message = SDL_GetError();
            SDL_DestroyTexture(texture);
            throw new IOException(message);
        }

        return texture;
    }
}
