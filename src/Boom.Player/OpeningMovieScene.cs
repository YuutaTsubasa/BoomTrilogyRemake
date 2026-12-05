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
        try { _texture = YuvTexture.Create(renderer, frames); }
        catch { _font?.Dispose(); throw; }

        var availableHeight = hasCaptions ? FILM_HEIGHT : MenuPainter.HEIGHT;
        var scale = Math.Min((float)MenuPainter.WIDTH / frames.Width, availableHeight / frames.Height);
        _film = new() { w = frames.Width * scale, h = frames.Height * scale };
        _film.x = (MenuPainter.WIDTH - _film.w) * HALF;
        _film.y = (availableHeight - _film.h) * HALF;
    }

    public void Draw(YuvMovieFrames frames, MovieCaption? cue, string? png = null)
    {
        YuvTexture.Update(_texture, frames);
        var target = _film;
        if (!SDL_SetRenderDrawColor(_renderer, byte.MinValue, byte.MinValue, byte.MinValue, byte.MaxValue)
            || !SDL_RenderClear(_renderer) || !SDL_RenderTexture(_renderer, _texture, null, &target))
            throw new IOException(SDL_GetError());

        if (cue is {} caption && _font != null)
            _Caption(_font, caption);

        if (png != null)
            PlayerTexture.Snapshot(_renderer, png);

        if (!SDL_RenderPresent(_renderer))
            throw new IOException(SDL_GetError());
    }

    private void _Caption(MenuFont font, MovieCaption cue)
    {
        if (!_wrapped.TryGetValue(cue, out var lines))
            _wrapped.Add(cue, lines = _Wrap(font, cue.Text));
        var top = FILM_HEIGHT + (MenuPainter.HEIGHT - FILM_HEIGHT - LINE * lines.Length) * HALF;
        Array.ForEach(lines, text =>
        {
            font.Draw(_renderer, text, MenuPainter.WIDTH * HALF, top, SIZE, cue.ColorRgb ?? WHITE);
            top += LINE;
        });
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

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        SDL_DestroyTexture(_texture);
        _font?.Dispose();
    }
}
