using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.Json;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Display.Hud;

public readonly record struct HudQuad(Vector2 Min, Vector2 Max, Vector2 UvMin, Vector2 UvMax, Vector4 Color);
public readonly record struct HudFontMetrics(int Em, int Cell, int Columns, string Letters, float[] Advance);

public sealed unsafe class HudFont
{
    public const string ATLAS_ID = "ui.font.barlow", METRICS_ID = "ui.font.metrics";
    private const int EMPTY = 0, MISSING = -1, OVERHANG = 3, RGBA = 4;
    private const char REPLACEMENT = '?';
    private const float ASCENT_PAD = .18f;
    private readonly HudFontMetrics _metrics;
    private readonly int _replacement;
    public int Width { get; }
    public int Height { get; }
    public byte[] Rgba { get; }

    public HudFont(HudFontMetrics metrics, int width, int height, byte[] rgba)
    {
        if (!_Sized(metrics) || !_Spaced(metrics) || !_Fits(metrics, width, height) || rgba.Length != (long)width * height * RGBA)
            throw new InvalidDataException("The HUD font metrics do not match its atlas.");

        _metrics = metrics;
        _replacement = Math.Max(EMPTY, metrics.Letters.IndexOf(REPLACEMENT));
        (Width, Height, Rgba) = (width, height, rgba);
    }

    private static bool _Sized(HudFontMetrics metrics) =>
        metrics.Em > EMPTY && metrics.Cell > OVERHANG && metrics.Columns > EMPTY && !string.IsNullOrEmpty(metrics.Letters);

    private static bool _Spaced(HudFontMetrics metrics) => metrics.Advance != null && metrics.Advance.Length == metrics.Letters.Length
        && metrics.Advance.All(value => float.IsFinite(value) && value >= EMPTY);

    private static bool _Fits(HudFontMetrics metrics, int width, int height) => (long)metrics.Cell * metrics.Columns <= width
        && metrics.Letters.Length <= (long)(height / metrics.Cell) * metrics.Columns;

    public static HudFont Read(byte[] metrics, byte[] png)
    {
        var parsed = JsonSerializer.Deserialize<HudFontMetrics?>(metrics) ?? throw new InvalidDataException("The HUD font metrics are empty.");
        fixed (byte* source = png)
        {
            var input = SDL_IOFromConstMem((nint)source, (nuint)png.Length);
            if (input == null)
                throw new IOException(SDL_GetError());

            var loaded = SDL_LoadPNG_IO(input, true);
            if (loaded == null)
                throw new InvalidDataException(SDL_GetError());

            var surface = SDL_ConvertSurface(loaded, SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888);
            SDL_DestroySurface(loaded);
            if (surface == null)
                throw new IOException(SDL_GetError());

            try
            {
                var (width, height, pitch) = (surface->w, surface->h, surface->pitch);
                var rgba = new byte[width * height * RGBA];
                Array.ForEach(Enumerable.Range(EMPTY, height).ToArray(), row =>
                    new ReadOnlySpan<byte>((byte*)surface->pixels + row * pitch, width * RGBA).CopyTo(rgba.AsSpan(row * width * RGBA)));
                return new HudFont(parsed, width, height, rgba);
            }
            finally { SDL_DestroySurface(surface); }
        }
    }

    public float Measure(string text, float size) => _Glyphs(text).Sum(index => _metrics.Advance[index]) * size / _metrics.Em;

    public HudQuad[] Line(string text, Vector2 topLeft, float size, Vector4 color)
    {
        var scale = size / _metrics.Em;
        var height = _metrics.Cell - OVERHANG;
        var top = topLeft.Y - ASCENT_PAD * size;
        var atlas = new Vector2(Width, Height);
        return _Glyphs(text).Aggregate((X: topLeft.X, Quads: new List<HudQuad>()), (line, index) =>
        {
            var width = Math.Min(_metrics.Cell - OVERHANG, MathF.Ceiling(_metrics.Advance[index]) + OVERHANG);
            var cell = new Vector2(index % _metrics.Columns, index / _metrics.Columns) * _metrics.Cell;
            var min = new Vector2(line.X, top);
            line.Quads.Add(new(min, min + new Vector2(width, height) * scale, cell / atlas, (cell + new Vector2(width, height)) / atlas, color));
            return (line.X + _metrics.Advance[index] * scale, line.Quads);
        }).Quads.ToArray();
    }

    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP004", Justification = "StringRuneEnumerator holds no resource: its Dispose does nothing.")]
    private int[] _Glyphs(string text) => text.EnumerateRunes().Select(rune =>
    {
        var index = rune.IsBmp ? _metrics.Letters.IndexOf((char)rune.Value) : MISSING;
        return index < EMPTY ? _replacement : index;
    }).ToArray();
}
