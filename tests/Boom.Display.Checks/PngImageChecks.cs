using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class PngImageChecks
{
    private const int WIDTH = 2, HEIGHT = 2, INCOMPLETE_ROW = 7, EMPTY_WIDTH = 0;
    private const string PALETTE_PNG = "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAMAAABFaP0WAAAACVBMVEX/AAAA//8QIDBxNpOIAAAAA3RSTlP/gAB/bWh4AAAADklEQVR4nGNgYGRgYgQAAA8ABSvcZE8AAAAASUVORK5CYII=";
    private const string RGBA_HEX = "FF0000FF00FFFF801020300000FFFF80";

    [TestMethod]
    public void IndexedTransparencyAndRowOrderSurviveAPngRoundTrip()
    {
        var image = PngImage.Decode(Convert.FromBase64String(PALETTE_PNG));
        var rgba = Convert.FromHexString(RGBA_HEX);
        Assert.AreEqual(WIDTH, image.Width);
        Assert.AreEqual(HEIGHT, image.Height);
        CollectionAssert.AreEqual(rgba, image.Rgba);
        var reloaded = PngImage.Decode(PngImage.Encode(image));
        CollectionAssert.AreEqual(rgba, reloaded.Rgba);
    }

    [TestMethod]
    public void IncompleteRowsAndInvalidImagesFailBeforeReturningPixels()
    {
        Assert.ThrowsExactly<ArgumentException>(() => PngImage.Encode(new(WIDTH, HEIGHT, new byte[INCOMPLETE_ROW])));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PngImage.Encode(new(EMPTY_WIDTH, HEIGHT, [])));
        Assert.ThrowsExactly<IOException>(() => PngImage.Decode(Convert.FromHexString(RGBA_HEX)));
    }
}
