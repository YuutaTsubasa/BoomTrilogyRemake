using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class YuvMovieFrameChecks
{
    private const string HEADER = "YUV4MPEG2 W3 H1 F30:1 Ip A1:1 C420jpeg XCOLORRANGE=FULL\n", FRAME = "FRAME\n";
    private const int WIDTH = 3, HEIGHT = 1, CHROMA_WIDTH = 2, CHROMA_HEIGHT = 1, LAST = 1;
    private const double RATE = 30d, ONE_SECOND = 1d;
    private static readonly byte[] FIRST_FRAME = [1, 2, 3, 4, 5, 6, 7], SECOND_FRAME = [7, 6, 5, 4, 3, 2, 1];

    [TestMethod]
    public void ReadsOddSizedLumaAndChromaPlanesUpToTheLastFrame()
    {
        using var stream = new MemoryStream([..Encoding.ASCII.GetBytes(HEADER + FRAME), ..FIRST_FRAME, ..Encoding.ASCII.GetBytes(FRAME), ..SECOND_FRAME]);
        var frames = new YuvMovieFrames(stream);
        Assert.AreEqual(WIDTH, frames.Width);
        Assert.AreEqual(HEIGHT, frames.Height);
        Assert.AreEqual(CHROMA_WIDTH, frames.ChromaWidth);
        Assert.AreEqual(CHROMA_HEIGHT, frames.ChromaHeight);
        Assert.AreEqual(ONE_SECOND / RATE, frames.Seconds);
        Assert.IsTrue(frames.FullRange);
        Assert.IsTrue(frames.Next());
        CollectionAssert.AreEqual(FIRST_FRAME, frames.Pixels.ToArray());
        Assert.IsTrue(frames.Next());
        CollectionAssert.AreEqual(SECOND_FRAME, frames.Pixels.ToArray());
        Assert.IsFalse(frames.Next());
    }

    [TestMethod]
    [DataRow("YUV4MPEG2 W3 H1 F30:1 C420p10\n")]
    [DataRow("YUV4MPEG2 W0 H1 F30:1 C420\n")]
    [DataRow("YUV4MPEG2 W3 H1 F30:0 C420\n")]
    [DataRow("YUV4MPEG2 W3 H1 F9999:1 C420\n")]
    public void RejectsUnsupportedFrameHeaders(string header)
    {
        using var bytes = new MemoryStream(Encoding.ASCII.GetBytes(header));
        Assert.ThrowsExactly<InvalidDataException>(() => new YuvMovieFrames(bytes));
    }

    [TestMethod]
    public void DistinguishesCleanEndOfMovieFromIncompleteHeadersAndPixels()
    {
        using var pixels = new MemoryStream([..Encoding.ASCII.GetBytes(HEADER + FRAME), ..FIRST_FRAME[..^LAST]]);
        Assert.ThrowsExactly<EndOfStreamException>(() => new YuvMovieFrames(pixels).Next());
        using var header = new MemoryStream(Encoding.ASCII.GetBytes(HEADER + FRAME[..^LAST]));
        Assert.ThrowsExactly<EndOfStreamException>(() => new YuvMovieFrames(header).Next());
    }
}
