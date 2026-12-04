using Boom.Remake.Assets;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal static unsafe class YuvTexture
{
    public static SDL_Texture* Create(SDL_Renderer* renderer, YuvMovieFrames frames)
    {
        var properties = SDL_CreateProperties();
        try
        {
            if (!SDL_SetNumberProperty(properties, SDL_PROP_TEXTURE_CREATE_FORMAT_NUMBER, (long)SDL_PixelFormat.SDL_PIXELFORMAT_IYUV)
                || !SDL_SetNumberProperty(properties, SDL_PROP_TEXTURE_CREATE_ACCESS_NUMBER, (long)SDL_TextureAccess.SDL_TEXTUREACCESS_STREAMING)
                || !SDL_SetNumberProperty(properties, SDL_PROP_TEXTURE_CREATE_WIDTH_NUMBER, frames.Width)
                || !SDL_SetNumberProperty(properties, SDL_PROP_TEXTURE_CREATE_HEIGHT_NUMBER, frames.Height)
                || frames.FullRange && !SDL_SetNumberProperty(properties, SDL_PROP_TEXTURE_CREATE_COLORSPACE_NUMBER, (long)SDL_Colorspace.SDL_COLORSPACE_JPEG))
                throw new IOException(SDL_GetError());

            var texture = SDL_CreateTextureWithProperties(renderer, properties);
            return texture == null ? throw new IOException(SDL_GetError()) : texture;
        }
        finally { SDL_DestroyProperties(properties); }
    }

    public static void Update(SDL_Texture* texture, YuvMovieFrames frames)
    {
        fixed (byte* y = frames.Pixels.Span)
        {
            var u = y + frames.Width * frames.Height;
            if (!SDL_UpdateYUVTexture(texture, null, y, frames.Width, u, frames.ChromaWidth, u + frames.ChromaWidth * frames.ChromaHeight, frames.ChromaWidth))
                throw new IOException(SDL_GetError());
        }
    }
}
