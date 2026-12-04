using Boom.Remake.Assets;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class OpeningMovieScene : IDisposable
{
    private const float FILM_HEIGHT = 451f, SIZE = 19.5f, LINE = 23f, MARGIN = .9f, HALF = .5f;
    private const int EMPTY = 0;
    private const uint WHITE = 0xffffff;
    private const char SPACE = ' ';
    private readonly SDL_Renderer* _renderer;
    private readonly SDL_Texture* _texture;
    private readonly MenuFont? _font;
    private readonly SDL_FRect _film;
    private readonly Dictionary<MovieCaption, string[]> _wrapped = [];
    private bool _disposed;

    public OpeningMovieScene(SDL_Renderer* renderer, LocalBundleReader bundle, YuvMovieFrames frames, bool hasCaptions)
    {
        _renderer = renderer;
        if (!SDL_SetRenderLogicalPresentation(renderer, MenuPainter.WIDTH, MenuPainter.HEIGHT, SDL_RendererLogicalPresentation.SDL_LOGICAL_PRESENTATION_LETTERBOX))
            throw new IOException(SDL_GetError());

        _font = hasCaptions ? new(renderer, bundle) : null;
        try { _texture = _Texture(renderer, frames); }
        catch { _font?.Dispose(); throw; }
        var availableHeight = hasCaptions ? FILM_HEIGHT : MenuPainter.HEIGHT;
        var scale = Math.Min((float)MenuPainter.WIDTH / frames.Width, availableHeight / frames.Height);
        _film = new() { w = frames.Width * scale, h = frames.Height * scale };
        _film.x = (MenuPainter.WIDTH - _film.w) * HALF;
        _film.y = (availableHeight - _film.h) * HALF;
    }

    public void Draw(YuvMovieFrames frames, MovieCaption? cue, string? png = null)
    {
        fixed (byte* y = frames.Pixels.Span)
        {
            var u = y + frames.Width * frames.Height;
            if (!SDL_UpdateYUVTexture(_texture, null, y, frames.Width, u, frames.ChromaWidth, u + frames.ChromaWidth * frames.ChromaHeight, frames.ChromaWidth))
                throw new IOException(SDL_GetError());
        }
        var target = _film;
        if (!SDL_SetRenderDrawColor(_renderer, byte.MinValue, byte.MinValue, byte.MinValue, byte.MaxValue)
            || !SDL_RenderClear(_renderer) || !SDL_RenderTexture(_renderer, _texture, null, &target))
            throw new IOException(SDL_GetError());

        if (cue != null && _font != null)
        {
            if (!_wrapped.TryGetValue(cue, out var lines))
                _wrapped.Add(cue, lines = _Wrap(_font, cue.Text));
            var top = FILM_HEIGHT + (MenuPainter.HEIGHT - FILM_HEIGHT - LINE * lines.Length) * HALF;
            Array.ForEach(lines, text =>
            {
                _font.Draw(_renderer, text, MenuPainter.WIDTH * HALF, top, SIZE, cue.ColorRgb ?? WHITE);
                top += LINE;
            });
        }
        if (png != null)
            PlayerTexture.Snapshot(_renderer, png);
        if (!SDL_RenderPresent(_renderer))
            throw new IOException(SDL_GetError());
    }

    private static string[] _Wrap(MenuFont font, string text)
    {
        var lines = new List<string>();
        var current = string.Empty;
        Array.ForEach(text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), word =>
        {
            var joined = current.Length == EMPTY ? word : current + SPACE + word;
            if (current.Length != EMPTY && font.Width(joined, SIZE) > MenuPainter.WIDTH * MARGIN)
            {
                lines.Add(current);
                current = word;
                return;
            }

            current = joined;
        });
        if (current.Length != EMPTY)
            lines.Add(current);
        return lines.ToArray();
    }

    private static SDL_Texture* _Texture(SDL_Renderer* renderer, YuvMovieFrames frames)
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

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        SDL_DestroyTexture(_texture);
        _font?.Dispose();
    }
}
