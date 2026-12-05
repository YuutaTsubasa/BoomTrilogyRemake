using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display.Hud;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuText : IDisposable
{
    private const int BYTES_PER_PIXEL = 4;
    private const float DEBUG_CELL = 8f, HALF = .5f, MIN_SIZE = 8f;
    private readonly SDL_Renderer* _renderer;
    private readonly HudFont? _font;
    private readonly SDL_Texture* _texture;

    public MenuText(SDL_Renderer* renderer, LocalBundleReader bundle)
    {
        _renderer = renderer;
        if (!bundle.TryRead(HudFont.METRICS_ID, out var metrics) || !bundle.TryRead(HudFont.ATLAS_ID, out var png))
            return;

        _font = HudFont.Read(metrics, png);
        _texture = SDL_CreateTexture(renderer, SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888, SDL_TextureAccess.SDL_TEXTUREACCESS_STATIC, _font.Width, _font.Height);
        fixed (byte* pixels = _font.Rgba)
        {
            if (_texture == null || !SDL_UpdateTexture(_texture, null, (nint)pixels, _font.Width * BYTES_PER_PIXEL)
                || !SDL_SetTextureBlendMode(_texture, (SDL_BlendMode)SDL_BLENDMODE_BLEND))
            {
                var message = SDL_GetError();
                Dispose();
                throw new IOException(message);
            }
        }
    }

    public void Draw(string text, float center, float y, float size, float width)
    {
        if (string.IsNullOrEmpty(text))
            return;

        if (_font == null)
        {
            using var runes = text.EnumerateRunes();
            var clipped = string.Concat(runes.Take((int)(width / DEBUG_CELL)));
            SDL_RenderDebugText(_renderer, center - clipped.Length * DEBUG_CELL * HALF, y, clipped);
            return;
        }

        var fitted = Math.Clamp(size * width / Math.Max(MIN_SIZE, _font.Measure(text, size)), MIN_SIZE, size);
        var left = center - Math.Min(width, _font.Measure(text, fitted)) * HALF;
        var atlas = new Vector2(_font.Width, _font.Height);
        Array.ForEach(_font.Line(text, new(left, y), fitted, Vector4.One), glyph =>
        {
            if (glyph.Max.X > left + width)
                return;

            var source = Rect(glyph.UvMin * atlas, glyph.UvMax * atlas);
            var target = Rect(glyph.Min, glyph.Max);
            if (!SDL_RenderTexture(_renderer, _texture, &source, &target))
                throw new IOException(SDL_GetError());
        });

        static SDL_FRect Rect(Vector2 min, Vector2 max) => new() { x = min.X, y = min.Y, w = max.X - min.X, h = max.Y - min.Y };
    }

    public void Dispose()
    {
        if (_texture == null)
            return;

        SDL_DestroyTexture(_texture);
    }
}
