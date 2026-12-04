using Boom.Remake.Assets;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class OpeningMovieScene : IDisposable
{
    private const float FILM_HEIGHT = 451f, SIZE = 19.5f, LINE = 23f, MARGIN = .9f, HALF = .5f;
    private const int EMPTY = 0;
    private const uint WHITE = 0xffffff, SHADOW = 0x131820;
    private const float SHADOW_OFFSET = 1.5f;
    private const char SPACE = ' ';
    private readonly SDL_Renderer* _renderer;
    private readonly SDL_Texture* _texture;
    private readonly MenuFont _font;
    private readonly SDL_FRect _film;
    private readonly bool _widescreen;
    private readonly Dictionary<MovieCaption, string[]> _wrapped = [];
    private bool _disposed;

    public OpeningMovieScene(SDL_Renderer* renderer, LocalBundleReader bundle, YuvMovieFrames frames, bool widescreen)
    {
        _widescreen = widescreen;
        _renderer = renderer;
        if (!SDL_SetRenderLogicalPresentation(renderer, MenuPainter.WIDTH, MenuPainter.HEIGHT, SDL_RendererLogicalPresentation.SDL_LOGICAL_PRESENTATION_LETTERBOX))
            throw new IOException(SDL_GetError());

        _font = new(renderer, bundle);
        try { _texture = YuvTexture.Create(renderer, frames); }
        catch { _font.Dispose(); throw; }
        var height = widescreen ? MenuPainter.HEIGHT : FILM_HEIGHT;
        var scale = Math.Min((float)MenuPainter.WIDTH / frames.Width, height / frames.Height);
        _film = new() { w = frames.Width * scale, h = frames.Height * scale };
        _film.x = (MenuPainter.WIDTH - _film.w) * HALF;
        _film.y = (height - _film.h) * HALF;
    }

    public void Draw(YuvMovieFrames frames, MovieCaption? cue, string? png = null)
    {
        YuvTexture.Update(_texture, frames);
        var target = _film;
        if (!SDL_SetRenderDrawColor(_renderer, byte.MinValue, byte.MinValue, byte.MinValue, byte.MaxValue)
            || !SDL_RenderClear(_renderer) || !SDL_RenderTexture(_renderer, _texture, null, &target))
            throw new IOException(SDL_GetError());

        if (cue != null)
        {
            if (!_wrapped.TryGetValue(cue, out var lines))
                _wrapped.Add(cue, lines = _Wrap(cue.Text));
            var top = _widescreen ? MenuPainter.HEIGHT * MARGIN - LINE * lines.Length : FILM_HEIGHT + (MenuPainter.HEIGHT - FILM_HEIGHT - LINE * lines.Length) * HALF;
            Array.ForEach(lines, text =>
            {
                if (_widescreen)
                    _font.Draw(_renderer, text, MenuPainter.WIDTH * HALF + SHADOW_OFFSET, top + SHADOW_OFFSET, SIZE, SHADOW);

                _font.Draw(_renderer, text, MenuPainter.WIDTH * HALF, top, SIZE, cue.ColorRgb ?? WHITE);
                top += LINE;
            });
        }
        if (png != null)
            PlayerTexture.Snapshot(_renderer, png);
        if (!SDL_RenderPresent(_renderer))
            throw new IOException(SDL_GetError());
    }

    private string[] _Wrap(string text)
    {
        var lines = new List<string>();
        var current = string.Empty;
        Array.ForEach(text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), word =>
        {
            var joined = current.Length == EMPTY ? word : current + SPACE + word;
            if (current.Length != EMPTY && _font.Width(joined, SIZE) > MenuPainter.WIDTH * MARGIN)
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
        _font.Dispose();
    }
}
