using System.Text;
using System.Text.Json;
using Boom.Remake.Display.Hud;
using Boom.Remake.Display.Scene;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Assets.AotChecks;

[TestClass]
public sealed class HudFontAotChecks
{
    private const int ATLAS_WIDTH = 16, ATLAS_HEIGHT = 8, RGBA = 4, FIRST = 0;
    private const string PNG_EXT = ".png", NULL_JSON = "null";
    private const string METRICS_JSON = "{\"Em\":10,\"Cell\":8,\"Columns\":2,\"Letters\":\"?A\",\"Advance\":[4,6]}";

    [TestMethod]
    public void ReadsHudFontMetricsWithoutJsonReflection()
    {
        Assert.IsFalse(JsonSerializer.IsReflectionEnabledByDefault);
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + PNG_EXT);
        try
        {
            var pixels = Enumerable.Range(FIRST, ATLAS_WIDTH * ATLAS_HEIGHT * RGBA).Select(index => (byte)index).ToArray();
            SceneCapture.SavePng(pixels, ATLAS_WIDTH, ATLAS_HEIGHT, path);
            var png = File.ReadAllBytes(path);
            var font = HudFont.Read(Encoding.UTF8.GetBytes(METRICS_JSON), png);
            Assert.AreEqual(ATLAS_WIDTH, font.Width);
            Assert.AreEqual(ATLAS_HEIGHT, font.Height);
            CollectionAssert.AreEqual(pixels, font.Rgba);
            Assert.ThrowsExactly<InvalidDataException>(() => HudFont.Read(Encoding.UTF8.GetBytes(NULL_JSON), png));
        }
        finally { File.Delete(path); }
    }
}
