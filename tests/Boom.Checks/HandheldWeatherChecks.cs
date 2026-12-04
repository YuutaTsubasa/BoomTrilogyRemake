using System.Numerics;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldWeatherChecks
{
    private const string TABLE = "00D745388F000000000100000004000800000000000000000000000000A0D4AA7F00000000";
    private const string FILTER = "ExampleFilter", PADDED = FILTER + "\0Other";
    private const int CLASS = 1, FIELD = 29;
    private const float HALF = 0.5f, WIDTH = 16f, HEIGHT = 9f, DEPTH = 8f, X = 11f, Y = 3f, FLAT = 0f;

    [TestMethod]
    public void ReadsTheNamedWeatherEffectAndSkipsOtherVolumeTypes()
    {
        byte[] data = [.. Convert.FromHexString(TABLE), .. Encoding.ASCII.GetBytes(PADDED)];
        Assert.AreEqual(FILTER, HandheldStageTag.ReadWeatherEffect(data));
        data[FIELD] = byte.MaxValue;
        Assert.IsNull(HandheldStageTag.ReadWeatherEffect(data));
        data[CLASS] = byte.MaxValue;
        Assert.IsNull(HandheldStageTag.ReadWeatherEffect(data));
    }

    [TestMethod]
    public void TestsThePlayersPositionInThePlacedVolume()
    {
        var center = new Vector3(X, Y, DEPTH);
        var space = new HandheldWeatherVolume(Matrix4x4.CreateTranslation(-center), -Vector3.One, Vector3.One);
        Assert.IsTrue(space.Contains(center));
        Assert.IsTrue(space.Contains(center + Vector3.UnitX));
        Assert.IsFalse(space.Contains(center + Vector3.UnitX * X));
    }

    [TestMethod]
    public void FitsTheAuthoredQuadToAWideOrRotatedCameraWithoutShiftingItsCenter()
    {
        var min = new Vector3(-X, -Y, DEPTH);
        var max = new Vector3(X, Y, DEPTH);
        var viewport = new Vector2(WIDTH, HEIGHT);
        var center = new Vector3(X, Y, DEPTH);
        var rotate = Matrix4x4.CreateScale(-Vector3.UnitX - Vector3.UnitZ + Vector3.UnitY);
        var frame = HandheldWeatherVolume.FitOverlay(min, max, viewport, center, rotate)!.Value;
        var halfSpan = new Vector3(viewport * HALF, FLAT);
        Assert.AreEqual(Vector3.Transform(center - halfSpan, rotate), Vector3.Transform(min, frame));
        Assert.AreEqual(Vector3.Transform(center + halfSpan, rotate), Vector3.Transform(max, frame));
        Assert.IsNull(HandheldWeatherVolume.FitOverlay(min, min, viewport, center, rotate));
        Assert.IsNull(HandheldWeatherVolume.FitOverlay(min, max, Vector2.Zero, center, rotate));
    }
}
