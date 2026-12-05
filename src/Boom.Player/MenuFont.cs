using System.Text.Json;
using System.Text;
using Boom.Remake.Assets;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuFont : IDisposable
{
    private readonly record struct Metrics(int Em, int Cell, int Columns, string Letters, float[] Advance);
    private const string ATLAS = "ui.font.barlow", METRICS = "ui.font.metrics";
    private const int EMPTY = 0, MISSING = -1;
    private const char REPLACEMENT = '?';
    private const int OVERHANG = 3;
    private const float ASCENT_PAD = .18f;
    private readonly PlayerTexture _texture;
    private readonly Metrics _metrics;
    private readonly int _replacement;

    public MenuFont(SDL_Renderer* renderer, LocalBundleReader bundle)
    {
        _metrics = JsonSerializer.Deserialize<Metrics?>(bundle.Read(METRICS)) ?? throw new InvalidDataException(METRICS);
        if (_metrics.Em <= EMPTY || _metrics.Cell <= OVERHANG || _metrics.Columns <= EMPTY
            || string.IsNullOrEmpty(_metrics.Letters) || _metrics.Advance == null || _metrics.Advance.Length != _metrics.Letters.Length
            || _metrics.Advance.Any(value => !float.IsFinite(value) || value < EMPTY))
            throw new InvalidDataException(METRICS);

        _replacement = Math.Max(EMPTY, _metrics.Letters.IndexOf(REPLACEMENT));
        _texture = new(renderer, bundle.Read(ATLAS));
        if ((long)_metrics.Cell * _metrics.Columns > _texture.Width || _metrics.Letters.Length > (long)(_texture.Height / _metrics.Cell) * _metrics.Columns)
        {
            _texture.Dispose();
            throw new InvalidDataException(METRICS);
        }
    }

    public const uint WHITE = 0xffffff, MUTED = 0xc3d2df, GOLD = 0xffce50;

    public void Draw(SDL_Renderer* renderer, string text, float center, float top, float size, bool gold = false) =>
        Draw(renderer, text, center, top, size, gold ? GOLD : WHITE);

    public float Width(string text, float size) => _Glyphs(text).Sum(index => _metrics.Advance[index]) * size / _metrics.Em;

    public string Fit(string text, float size, float available)
    {
        const string ELLIPSIS = "…";
        if (Width(text, size) <= available)
            return text;

        var remaining = available - Width(ELLIPSIS, size);
        using var runes = text.EnumerateRunes();
        var prefix = runes.TakeWhile(rune => (remaining -= Width(rune.ToString(), size)) >= EMPTY);
        return string.Concat(prefix) + ELLIPSIS;
    }

    public void Draw(SDL_Renderer* renderer, string text, float center, float top, float size, uint rgb) =>
        DrawFrom(renderer, text, center - Width(text, size) * MenuPainter.HALF, top, size, rgb);

    public void DrawFrom(SDL_Renderer* renderer, string text, float left, float top, float size, uint rgb = WHITE)
    {
        var scale = size / _metrics.Em;
        var glyphs = _Glyphs(text);
        var x = left;
        var color = System.Drawing.Color.FromArgb((int)rgb);
        if (!SDL_SetTextureColorMod(_texture.Handle, color.R, color.G, color.B))
            throw new IOException(SDL_GetError());

        Array.ForEach(glyphs, index =>
        {
            var width = Math.Min(_metrics.Cell - OVERHANG, MathF.Ceiling(_metrics.Advance[index]) + OVERHANG);
            var height = _metrics.Cell - OVERHANG;
            var region = new SDL_FRect { x = index % _metrics.Columns * _metrics.Cell, y = index / _metrics.Columns * _metrics.Cell, w = width, h = height };
            var target = new SDL_FRect { x = x, y = top - ASCENT_PAD * size, w = width * scale, h = height * scale };
            _texture.Draw(renderer, target, region);
            x += _metrics.Advance[index] * scale;
        });
    }

    private int[] _Glyphs(string text)
    {
        using var runes = text.EnumerateRunes();
        return runes.Select(rune =>
        {
            var index = rune.IsBmp ? _metrics.Letters.IndexOf((char)rune.Value) : MISSING;
            return index < EMPTY ? _replacement : index;
        }).ToArray();
    }

    public void Dispose() => _texture.Dispose();
}
