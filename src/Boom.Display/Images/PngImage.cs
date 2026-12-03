using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Assets;

public static unsafe class PngImage
{
    private const int COMPONENTS = 4;

    private const long STREAM_START = 0;
    private static SDL_PixelFormat _RgbaFormat => BitConverter.IsLittleEndian
        ? SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888 : SDL_PixelFormat.SDL_PIXELFORMAT_RGBA8888;

    public static SurfaceMap Decode(ReadOnlySpan<byte> data)
    {
        fixed (byte* source = data)
        {
            var input = SDL_IOFromConstMem((nint)source, (nuint)data.Length);
            if (input == null)
                throw new IOException(SDL_GetError());

            var image = SDL_LoadPNG_IO(input, true);
            if (image == null)
                throw new IOException(SDL_GetError());

            try { return _ReadRgba(image); }
            finally { SDL_DestroySurface(image); }
        }
    }

    private static SurfaceMap _ReadRgba(SDL_Surface* image)
    {
        var surface = SDL_ConvertSurface(image, _RgbaFormat);
        if (surface == null)
            throw new IOException(SDL_GetError());

        try
        {
            var pitch = checked(surface->w * COMPONENTS);
            var rgba = new byte[checked(pitch * surface->h)];
            fixed (byte* pixels = rgba)
            {
                if (!SDL_ConvertPixels(surface->w, surface->h, surface->format, surface->pixels, surface->pitch,
                    surface->format, (nint)pixels, pitch))
                    throw new IOException(SDL_GetError());
            }
            return new(surface->w, surface->h, rgba);
        }
        finally { SDL_DestroySurface(surface); }
    }

    public static byte[] Encode(SurfaceMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(map.Width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(map.Height);
        var pitch = checked(map.Width * COMPONENTS);
        if (map.Rgba == null || map.Rgba.Length != checked(pitch * map.Height))
            throw new ArgumentException("Expected tightly packed RGBA rows.", nameof(map));

        fixed (byte* pixels = map.Rgba)
        {
            var surface = SDL_CreateSurfaceFrom(map.Width, map.Height, _RgbaFormat, (nint)pixels, pitch);
            if (surface == null)
                throw new IOException(SDL_GetError());

            try { return _WriteSurface(surface); }
            finally { SDL_DestroySurface(surface); }
        }
    }

    private static byte[] _WriteSurface(SDL_Surface* surface)
    {
        var stream = SDL_IOFromDynamicMem();
        if (stream == null)
            throw new IOException(SDL_GetError());

        try
        {
            if (!SDL_SavePNG_IO(surface, stream, false))
                throw new IOException(SDL_GetError());

            var png = new byte[checked((int)SDL_GetIOSize(stream))];
            if (SDL_SeekIO(stream, STREAM_START, SDL_IOWhence.SDL_IO_SEEK_SET) < STREAM_START)
                throw new IOException(SDL_GetError());

            fixed (byte* destination = png)
            {
                if (SDL_ReadIO(stream, (nint)destination, (nuint)png.Length) != (nuint)png.Length)
                    throw new EndOfStreamException();
            }
            return png;
        }
        finally { SDL_CloseIO(stream); }
    }
}
