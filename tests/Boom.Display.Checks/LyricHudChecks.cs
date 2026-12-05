using System.Numerics;
using Boom.Remake.Display.Hud;
using Boom.Remake.Player.Lyric;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class LyricHudChecks
{
    private const int EM = 10, CELL = 8, COLUMNS = 16, ROWS = 2, RGBA = 4, RINGS = 42, COPIES = 2;
    private const uint WIDTH = 1280, HEIGHT = 720, SMALL = 360;
    private const string LETTERS = "?0123456789GINRS";
    private const float ADVANCE = 6;

    [TestMethod]
    public void RingCountSitsTopLeftWithAShadowAndScalesWithTheWindow()
    {
        var font = new HudFont(new(EM, CELL, COLUMNS, LETTERS, Enumerable.Repeat(ADVANCE, LETTERS.Length).ToArray()),
            CELL * COLUMNS, CELL * ROWS, new byte[CELL * COLUMNS * CELL * ROWS * RGBA]);
        var quads = LyricHud.Quads(font, RINGS, WIDTH, HEIGHT);
        var glyphs = LyricHud.LABEL.Length + RINGS.ToString().Length;
        Assert.HasCount(glyphs * COPIES, quads);
        Assert.AreEqual(LyricHud.LABEL.Length, quads.Count(quad => quad.Color == LyricHud.GOLD));
        Assert.AreEqual(RINGS.ToString().Length, quads.Count(quad => quad.Color == LyricHud.WHITE));
        Assert.AreEqual(glyphs, quads.Count(quad => quad.Color == LyricHud.NAVY));
        Assert.IsTrue(quads.All(quad => quad.Min.X > Vector2.Zero.X && quad.Max.X < WIDTH / COPIES && quad.Max.Y < HEIGHT / COPIES));
        var gold = quads.First(quad => quad.Color == LyricHud.GOLD);
        var shadow = quads.First(quad => quad.Color == LyricHud.NAVY);
        Assert.IsGreaterThan(gold.Min.X, shadow.Min.X);

        var small = LyricHud.Quads(font, RINGS, WIDTH, SMALL).First(quad => quad.Color == LyricHud.GOLD);
        Assert.AreEqual((gold.Max - gold.Min) * SMALL / HEIGHT, small.Max - small.Min);
    }

    [TestMethod]
    public void BundlesWithoutTheFontDrawNoHudButABrokenFontStillFails()
    {
        byte[] bytes = [RINGS];
        Assert.IsNull(LyricHud.Font(_ => null));
        Assert.IsNull(LyricHud.Font(id => id == HudFont.METRICS_ID ? bytes : null));
        Assert.IsNull(LyricHud.Font(id => id == HudFont.ATLAS_ID ? bytes : null));
        Assert.Throws<Exception>(() => LyricHud.Font(_ => bytes));
    }
}
