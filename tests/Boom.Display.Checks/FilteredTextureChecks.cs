using Boom.Remake.Display;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;

namespace Boom.Display.Checks;

[TestClass]
public sealed unsafe class FilteredTextureChecks
{
    private const int WIDTH = 16, HEIGHT = 8, SCALE = 2, PIXEL = sizeof(uint), HALF = WIDTH / 2;
    private const int RED = 0, GREEN = 1, BLUE = 2, ALPHA = 3;
    private const byte OPAQUE = byte.MaxValue, CLEAR = 0;
    private static readonly SDL_PixelFormat RGBA = BitConverter.IsLittleEndian
        ? SDL_PixelFormat.SDL_PIXELFORMAT_ABGR8888 : SDL_PixelFormat.SDL_PIXELFORMAT_RGBA8888;

    [TestMethod]
    [DataRow(CLEAR)]
    [DataRow(OPAQUE)]
    public void HiddenRedDoesNotTintTheScaledBlueEdge(byte background)
    {
        var source = Enumerable.Range(RED, WIDTH * HEIGHT)
            .SelectMany(i => i % WIDTH < HALF ? new byte[] { CLEAR, CLEAR, OPAQUE, OPAQUE } : [OPAQUE, CLEAR, CLEAR, CLEAR]).ToArray();
        var original = source.ToArray();
        var target = new byte[WIDTH * SCALE * HEIGHT * SCALE * PIXEL];
        fixed (byte* input = source, output = target)
        {
            var src = SDL_CreateSurfaceFrom(WIDTH, HEIGHT, RGBA, (nint)input, WIDTH * PIXEL);
            Assert.IsTrue(src != null);
            try
            {
                var dst = SDL_CreateSurfaceFrom(WIDTH * SCALE, HEIGHT * SCALE, RGBA, (nint)output, WIDTH * SCALE * PIXEL);
                Assert.IsTrue(dst != null);
                try { _Render(src, dst, background); }
                finally { SDL_DestroySurface(dst); }
            }
            finally { SDL_DestroySurface(src); }
        }

        CollectionAssert.AreEqual(original, source);
        const int EDGE = (WIDTH - 1) * PIXEL, BLUE_COVERAGE = 191, WHITE_REMAINDER = 64, TOLERANCE = 2;
        var remaining = background == CLEAR ? CLEAR : WHITE_REMAINDER;
        Assert.AreEqual(remaining, (int)target[EDGE + RED], TOLERANCE);
        Assert.AreEqual(remaining, (int)target[EDGE + GREEN], TOLERANCE);
        Assert.AreEqual(BLUE_COVERAGE + remaining, (int)target[EDGE + BLUE], TOLERANCE);
        Assert.AreEqual(OPAQUE, target[EDGE + ALPHA]);
    }

    private static void _Render(SDL_Surface* source, SDL_Surface* target, byte background)
    {
        var renderer = SDL_CreateSoftwareRenderer(target);
        Assert.IsTrue(renderer != null);
        try
        {
            var texture = FilteredTexture.Create(renderer, source);
            try
            {
                Assert.IsTrue(SDL_SetRenderDrawColor(renderer, background, background, background, OPAQUE));
                Assert.IsTrue(SDL_RenderClear(renderer) && SDL_RenderTexture(renderer, texture, null, null) && SDL_FlushRenderer(renderer));
            }
            finally { SDL_DestroyTexture(texture); }
        }
        finally { SDL_DestroyRenderer(renderer); }
    }
}
