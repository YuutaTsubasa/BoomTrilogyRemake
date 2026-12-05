using System.Numerics;
using System.Text.Json;
using Boom.Remake.Display;
using Boom.Remake.Display.Hud;
using Boom.Remake.Display.Scene;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using static SDL.SDL3;

namespace Boom.Display.Checks;

[TestClass]
public sealed class HudChecks
{
    private const int EM = 10, CELL = 8, COLUMNS = 2, ATLAS_WIDTH = 16, ATLAS_HEIGHT = 8, RGBA = 4, FIRST = 0, SECOND = 1, TOLERANCE = 2;
    private const float SIZE = 20, LEFT = 100, TOP = 50, QUESTION = 4, LETTER = 6, PAD = .18f, VISIBLE = 5, CLOSE = 1e-4f, HALF = .5f;
    private const uint SIDE = 16;
    private const string PNG = ".png", SEPARATOR = ",", LETTERS = "?A", TEXT = "AB", VULKAN = "BOOM_VULKAN_TEST_VIDEO", NO_VULKAN = "Set BOOM_VULKAN_TEST_VIDEO when a Vulkan driver is available for SDL GPU.";
    private static readonly Vector4 GOLD = new(1f, .8f, 0f, 1f);
    private static readonly HudFontMetrics METRICS = new(EM, CELL, COLUMNS, LETTERS, [QUESTION, LETTER]);

    [TestMethod]
    public void LinesPlaceGlyphsByAdvanceAndFallBackToTheReplacement()
    {
        var font = new HudFont(METRICS, ATLAS_WIDTH, ATLAS_HEIGHT, _White());
        var scale = SIZE / EM;
        Assert.AreEqual((LETTER + QUESTION) * scale, font.Measure(TEXT, SIZE));
        var quads = font.Line(TEXT, new(LEFT, TOP), SIZE, GOLD);
        Assert.HasCount(TEXT.Length, quads);
        var top = TOP - PAD * SIZE;
        _Near(new(LEFT, top), quads[FIRST].Min);
        _Near(new(LEFT + VISIBLE * scale, top + VISIBLE * scale), quads[FIRST].Max);
        _Near(new(CELL / (float)ATLAS_WIDTH, FIRST), quads[FIRST].UvMin);
        _Near(new(LEFT + LETTER * scale, top), quads[SECOND].Min);
        _Near(Vector2.Zero, quads[SECOND].UvMin);
        Assert.IsTrue(quads.All(quad => quad.Color == GOLD));

        Assert.ThrowsExactly<InvalidDataException>(() => new HudFont(METRICS, CELL, ATLAS_HEIGHT, new byte[CELL * ATLAS_HEIGHT * RGBA]));
        Assert.ThrowsExactly<InvalidDataException>(() => new HudFont(METRICS with { Advance = [QUESTION] }, ATLAS_WIDTH, ATLAS_HEIGHT, _White()));
        Assert.ThrowsExactly<InvalidDataException>(() => new HudFont(METRICS, ATLAS_WIDTH, ATLAS_HEIGHT, new byte[RGBA]));
    }

    [TestMethod]
    public void FontReadsItsPngAtlasAsRgba()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + PNG);
        try
        {
            var pixels = Enumerable.Range(FIRST, ATLAS_WIDTH * ATLAS_HEIGHT * RGBA).Select(i => (byte)i).ToArray();
            SceneCapture.SavePng(pixels, ATLAS_WIDTH, ATLAS_HEIGHT, path);
            var font = HudFont.Read(JsonSerializer.SerializeToUtf8Bytes(METRICS), File.ReadAllBytes(path));
            Assert.AreEqual(ATLAS_WIDTH, font.Width);
            Assert.AreEqual(ATLAS_HEIGHT, font.Height);
            CollectionAssert.AreEqual(pixels, font.Rgba);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public unsafe void QuadsBlendOverTheFrameWithTheTopAtTheTop()
    {
        var driver = Environment.GetEnvironmentVariable(VULKAN);
        if (string.IsNullOrEmpty(driver))
            Assert.Inconclusive(NO_VULKAN);

        var previous = SDL_GetHint(SDL_HINT_VIDEO_DRIVER);
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, driver, SDL.SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_InitSubSystem(SDL.SDL_InitFlags.SDL_INIT_VIDEO), SDL_GetError());
        try
        {
            using var gpu = new VulkanDevice(null);
            using var hud = new HudRenderer(gpu, new HudFont(METRICS, ATLAS_WIDTH, ATLAS_HEIGHT, _White()));
            HudQuad[] quads = [new(Vector2.Zero, new(SIDE * HALF, SIDE * HALF), Vector2.Zero, Vector2.One, GOLD)];
            var pixels = SceneCapture.Rgba(gpu, SIDE, SIDE, (commands, target, width, height) =>
                hud.Render(commands, target, width, height, quads, Vector4.UnitW));
            _AssertPixel(pixels, FIRST, FIRST, [byte.MaxValue, (byte)(GOLD.Y * byte.MaxValue), byte.MinValue]);
            _AssertPixel(pixels, (int)SIDE - SECOND, FIRST, [byte.MinValue, byte.MinValue, byte.MinValue]);
            _AssertPixel(pixels, FIRST, (int)SIDE - SECOND, [byte.MinValue, byte.MinValue, byte.MinValue]);
        }
        finally
        {
            SDL_QuitSubSystem(SDL.SDL_InitFlags.SDL_INIT_VIDEO);
            if (previous == null)
                SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
            else
                SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, previous, SDL.SDL_HintPriority.SDL_HINT_OVERRIDE);
        }
    }

    private static void _AssertPixel(byte[] rgba, int column, int row, byte[] expected)
    {
        var pixel = rgba.AsSpan((row * (int)SIDE + column) * RGBA, expected.Length).ToArray();
        Assert.IsTrue(pixel.Zip(expected).All(pair => Math.Abs(pair.First - pair.Second) <= TOLERANCE), string.Join(SEPARATOR, pixel.Prepend((byte)row).Prepend((byte)column)));
    }

    private static void _Near(Vector2 expected, Vector2 actual) => Assert.IsLessThan(CLOSE, Vector2.Distance(expected, actual), actual.ToString());

    private static byte[] _White() => Enumerable.Repeat(byte.MaxValue, ATLAS_WIDTH * ATLAS_HEIGHT * RGBA).ToArray();
}
