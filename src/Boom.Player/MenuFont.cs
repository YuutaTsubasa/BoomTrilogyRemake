using System.Text.Json;
using Boom.Remake.Assets;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuFont : IDisposable
{
    private sealed record Metrics(int Em, int Cell, int Columns, string Letters, float[] Advance);
    private const string ATLAS = "ui.font.barlow", METRICS = "ui.font.metrics";
    private const int EMPTY = 0;
    private const int OVERHANG = 3;
    private const float ASCENT_PAD = .18f;
    private readonly PlayerTexture _texture;
    private readonly Metrics _metrics;

    public MenuFont(SDL_Renderer* renderer, LocalBundleReader bundle)
    {
        _metrics = JsonSerializer.Deserialize<Metrics>(bundle.Read(METRICS)) ?? throw new InvalidDataException(METRICS);
        if (_metrics.Em <= EMPTY || _metrics.Cell <= OVERHANG || _metrics.Columns <= EMPTY
            || _metrics.Letters == null || _metrics.Advance == null || _metrics.Advance.Length != _metrics.Letters.Length
            || _metrics.Advance.Any(value => !float.IsFinite(value) || value < EMPTY))
            throw new InvalidDataException(METRICS);

        _texture = new(renderer, bundle.Read(ATLAS));
        if ((long)_metrics.Cell * _metrics.Columns > _texture.Width || _metrics.Letters.Length > (long)(_texture.Height / _metrics.Cell) * _metrics.Columns)
        {
            _texture.Dispose();
            throw new InvalidDataException(METRICS);
        }
    }

    public void Draw(SDL_Renderer* renderer, string text, float center, float top, float size, bool gold = false)
    {
        const byte GOLD_G = 206, GOLD_B = 80;
        var scale = size / _metrics.Em;
        var glyphs = text.Select(letter => _metrics.Letters.IndexOf(letter)).ToArray();
        if (glyphs.Any(index => index < EMPTY))
            throw new InvalidDataException($"Missing menu glyph in {text}.");

        var x = center - glyphs.Sum(index => _metrics.Advance[index]) * scale * MenuPainter.HALF;
        if (!SDL_SetTextureColorMod(_texture.Handle, byte.MaxValue, gold ? GOLD_G : byte.MaxValue, gold ? GOLD_B : byte.MaxValue))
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

    public void Dispose() => _texture.Dispose();
}
