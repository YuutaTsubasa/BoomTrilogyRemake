using System.Numerics;
using System.Text;
using System.Text.Json;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldWeatherCatalogChecks
{
    private const float ANGLE = 0.45f, OFFSET = 2.75f;
    private const long START = 0;
    private const string EFFECT = "Mist", MODEL = "WeatherQuad", TRUNCATED = """[{"effect":"Mist","model":"WeatherQuad"}]""";

    [TestMethod]
    public void RestoresTransformedVolumesFromTheImportedFile()
    {
        var transform = Matrix4x4.CreateRotationZ(ANGLE) * Matrix4x4.CreateTranslation(Vector3.One * OFFSET);
        var zone = new HandheldWeatherZone(EFFECT, MODEL, new(transform, -Vector3.One, Vector3.One + Vector3.UnitZ));
        using var file = new MemoryStream();
        HandheldWeatherCatalog.Write(file, [zone]);
        file.Position = START;
        var restored = HandheldWeatherCatalog.Read(file).Single();
        Assert.AreEqual(zone, restored);
    }

    [TestMethod]
    public void RequiresTheBoundsAndTransformInTheImportedFile()
    {
        using var file = new MemoryStream(Encoding.UTF8.GetBytes(TRUNCATED));
        Assert.ThrowsExactly<JsonException>(() => HandheldWeatherCatalog.Read(file));
    }
}
