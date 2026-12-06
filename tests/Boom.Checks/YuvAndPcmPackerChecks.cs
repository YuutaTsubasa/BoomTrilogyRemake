using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class YuvAndPcmPackerChecks
{
    private const int ZERO = 0, ONE = 1, TWO = 2, THREE = 3, FOUR = 4, FIVE = 5;
    private const int FPS_NUM = 60, FPS_DEN = 1, RATE_48K = 48000, RATE_24K = 24000, RATE_44K = 44100;
    private const byte LUMA_BASE = 20, U_BASE = 100, V_BASE = 180, PAD_BYTE = 0xEE;
    private const short SAMPLE_LOW = 1000, SAMPLE_HIGH = 3000, SAMPLE_MID = 2000;

    [TestMethod]
    public void PacksPaddedPlanarYuv420IntoValidYuvMovieFrames()
    {
        const int WIDTH = 4, HEIGHT = 2, Y_STRIDE = 6, UV_STRIDE = 4, CHROMA_W = 2;
        var yRow0 = Enumerable.Range(ZERO, WIDTH).Select(i => (byte)(LUMA_BASE + i)).ToArray();
        var yRow1 = Enumerable.Range(WIDTH, WIDTH).Select(i => (byte)(LUMA_BASE + i)).ToArray();
        byte[] yPlane = [..yRow0, PAD_BYTE, PAD_BYTE, ..yRow1, PAD_BYTE, PAD_BYTE];
        var uValues = Enumerable.Range(ZERO, CHROMA_W).Select(i => (byte)(U_BASE + i)).ToArray();
        var vValues = Enumerable.Range(ZERO, CHROMA_W).Select(i => (byte)(V_BASE + i)).ToArray();
        byte[] uPlane = [..uValues, PAD_BYTE, PAD_BYTE];
        byte[] vPlane = [..vValues, PAD_BYTE, PAD_BYTE];
        var packed = new byte[Yuv420PlanarPacker.PackedByteCount(WIDTH, HEIGHT)];

        Yuv420PlanarPacker.Pack(
            new(ZERO, ZERO, WIDTH, HEIGHT),
            yPlane, new(Y_STRIDE, ONE),
            uPlane, new(UV_STRIDE, ONE),
            vPlane, new(UV_STRIDE, ONE),
            packed);

        using var stream = _BuildStream(WIDTH, HEIGHT, false, packed);
        var reader = new YuvMovieFrames(stream);
        Assert.AreEqual(WIDTH, reader.Width);
        Assert.AreEqual(HEIGHT, reader.Height);
        Assert.IsFalse(reader.FullRange);
        Assert.IsTrue(reader.Next());
        CollectionAssert.AreEqual(yRow0.Concat(yRow1).Concat(uValues).Concat(vValues).ToArray(), reader.Pixels.ToArray());
        Assert.IsFalse(reader.Next());
    }

    [TestMethod]
    public void PacksCroppedSemiPlanarNv12WithTightAndroidChromaBuffer()
    {
        const int ALLOC_W = 40, ALLOC_H = 6, CROP_LEFT = 2, CROP_TOP = 2, CROP_W = 36, CROP_H = 4;
        const int UV_ROW_STRIDE = 40, CHROMA_H = 3, CHROMA_W = 20;
        var yPlane = Enumerable.Range(ZERO, ALLOC_W * ALLOC_H).Select(index => (byte)(LUMA_BASE + index)).ToArray();
        var interleaved = Enumerable.Range(ZERO, CHROMA_H * UV_ROW_STRIDE)
            .Select(index => index % TWO == ZERO ? (byte)(U_BASE + index / TWO) : (byte)(V_BASE + index / TWO))
            .ToArray();
        var tightLength = (CHROMA_H - ONE) * UV_ROW_STRIDE + (CHROMA_W - ONE) * TWO + ONE;
        var tightU = interleaved[..tightLength];
        var tightV = interleaved[ONE..(ONE + tightLength)];
        var packed = new byte[Yuv420PlanarPacker.PackedByteCount(CROP_W, CROP_H)];

        Yuv420PlanarPacker.Pack(
            new(CROP_LEFT, CROP_TOP, CROP_W, CROP_H),
            yPlane, new(ALLOC_W, ONE),
            tightU, new(UV_ROW_STRIDE, TWO),
            tightV, new(UV_ROW_STRIDE, TWO),
            packed);

        var expectedY = Enumerable.Range(CROP_TOP, CROP_H)
            .SelectMany(row => Enumerable.Range(CROP_LEFT, CROP_W).Select(col => yPlane[row * ALLOC_W + col]))
            .ToArray();
        var expectedU = Enumerable.Range(CROP_TOP / TWO, CROP_H / TWO)
            .SelectMany(row => Enumerable.Range(CROP_LEFT / TWO, CROP_W / TWO).Select(col => tightU[row * UV_ROW_STRIDE + col * TWO]))
            .ToArray();
        var expectedV = Enumerable.Range(CROP_TOP / TWO, CROP_H / TWO)
            .SelectMany(row => Enumerable.Range(CROP_LEFT / TWO, CROP_W / TWO).Select(col => tightV[row * UV_ROW_STRIDE + col * TWO]))
            .ToArray();

        using var stream = _BuildStream(CROP_W, CROP_H, true, packed);
        var reader = new YuvMovieFrames(stream);
        Assert.IsTrue(reader.FullRange);
        Assert.IsTrue(reader.Next());
        CollectionAssert.AreEqual(expectedY.Concat(expectedU).Concat(expectedV).ToArray(), reader.Pixels.ToArray());
    }

    [TestMethod]
    public void PacksOddSizedFramesAndRejectsInvalidBuffersOrStrides()
    {
        var yPlane = Enumerable.Range(ZERO, FIVE * THREE).Select(i => (byte)(LUMA_BASE + i)).ToArray();
        var uPlane = Enumerable.Range(ZERO, THREE * TWO).Select(i => (byte)(U_BASE + i)).ToArray();
        var vPlane = Enumerable.Range(ZERO, THREE * TWO).Select(i => (byte)(V_BASE + i)).ToArray();
        var packed = new byte[Yuv420PlanarPacker.PackedByteCount(FIVE, THREE)];

        Yuv420PlanarPacker.Pack(
            new(ZERO, ZERO, FIVE, THREE),
            yPlane, new(FIVE, ONE),
            uPlane, new(THREE, ONE),
            vPlane, new(THREE, ONE),
            packed);

        using var stream = _BuildStream(FIVE, THREE, false, packed);
        var reader = new YuvMovieFrames(stream);
        Assert.AreEqual(THREE, reader.ChromaWidth);
        Assert.AreEqual(TWO, reader.ChromaHeight);
        Assert.IsTrue(reader.Next());
        CollectionAssert.AreEqual(yPlane.Concat(uPlane).Concat(vPlane).ToArray(), reader.Pixels.ToArray());

        Assert.ThrowsExactly<ArgumentException>(() => Yuv420PlanarPacker.Pack(
            new(ZERO, ZERO, FIVE, THREE),
            yPlane, new(FIVE, ONE),
            uPlane, new(THREE, ONE),
            vPlane, new(THREE, ONE),
            new byte[packed.Length - ONE]));

        Assert.ThrowsExactly<ArgumentException>(() => Yuv420PlanarPacker.Pack(
            new(ONE, ZERO, FIVE, THREE),
            yPlane, new(FIVE, ONE),
            uPlane, new(THREE, ONE),
            vPlane, new(THREE, ONE),
            packed));

        Assert.ThrowsExactly<ArgumentException>(() => Yuv420PlanarPacker.Pack(
            new(ZERO, ZERO, FIVE, THREE),
            yPlane, new(FIVE, ZERO),
            uPlane, new(THREE, ONE),
            vPlane, new(THREE, ONE),
            packed));

        Assert.ThrowsExactly<ArgumentException>(() => Yuv420PlanarPacker.Pack(
            new(ZERO, ZERO, FIVE, THREE),
            yPlane, new(ZERO, ONE),
            uPlane, new(THREE, ONE),
            vPlane, new(THREE, ONE),
            packed));

        Assert.ThrowsExactly<ArgumentException>(() => Yuv420PlanarPacker.Pack(
            new(ZERO, ZERO, FIVE, THREE),
            yPlane, new(FOUR, ONE),
            uPlane, new(THREE, ONE),
            vPlane, new(THREE, ONE),
            packed));
    }

    [TestMethod]
    public void DownmixesSurround51ToStereoPreservingCenterDialogueAndSurrounds()
    {
        const int SURROUND_5_1 = 6;
        const short DIALOGUE = 10000, ATTENUATED = 7071, LOUD = 30000, SILENT = 0;
        short[] surround =
        [
            SILENT, SILENT, DIALOGUE, SILENT, SILENT, SILENT,
            SILENT, SILENT, SILENT, SILENT, DIALOGUE, (short)(-DIALOGUE),
            LOUD, SILENT, LOUD, SILENT, LOUD, SILENT,
            SILENT, (short)(-LOUD), (short)(-LOUD), SILENT, SILENT, (short)(-LOUD)
        ];

        var stereo = PcmResampler.Resample(surround, RATE_48K, SURROUND_5_1, RATE_48K, TWO);
        Assert.AreEqual(RATE_48K, stereo.SampleRate);
        Assert.AreEqual(TWO, stereo.Channels);
        CollectionAssert.AreEqual(
            new short[]
            {
                ATTENUATED, ATTENUATED,
                ATTENUATED, (short)(-ATTENUATED),
                short.MaxValue, (short)Math.Round(LOUD * Math.Sqrt(ONE / (double)TWO)),
                (short)Math.Round(-LOUD * Math.Sqrt(ONE / (double)TWO)), short.MinValue
            },
            stereo.Samples);
    }

    [TestMethod]
    public void ResamplesPcmAcrossSampleRatesAndChannelLayouts()
    {
        var passthrough = PcmResampler.Resample([SAMPLE_LOW, SAMPLE_HIGH], RATE_24K, TWO, RATE_24K, TWO);
        Assert.AreEqual(RATE_24K, passthrough.SampleRate);
        Assert.AreEqual(TWO, passthrough.Channels);
        CollectionAssert.AreEqual(new short[] { SAMPLE_LOW, SAMPLE_HIGH }, passthrough.Samples);

        var monoToStereo = PcmResampler.Resample([SAMPLE_LOW, SAMPLE_MID, SAMPLE_HIGH, SAMPLE_HIGH], RATE_48K, ONE, RATE_24K, TWO);
        Assert.AreEqual(RATE_24K, monoToStereo.SampleRate);
        Assert.AreEqual(TWO, monoToStereo.Channels);
        CollectionAssert.AreEqual(new short[] { SAMPLE_LOW, SAMPLE_LOW, SAMPLE_HIGH, SAMPLE_HIGH }, monoToStereo.Samples);

        var stereoToMono = PcmResampler.Resample([SAMPLE_LOW, SAMPLE_HIGH, short.MaxValue, short.MaxValue], RATE_44K, TWO, RATE_44K, ONE);
        Assert.AreEqual(RATE_44K, stereoToMono.SampleRate);
        Assert.AreEqual(ONE, stereoToMono.Channels);
        CollectionAssert.AreEqual(new short[] { SAMPLE_MID, short.MaxValue }, stereoToMono.Samples);

        var upsampled = PcmResampler.Resample([short.MinValue, short.MaxValue], RATE_24K, ONE, RATE_48K, ONE);
        Assert.AreEqual(FOUR, upsampled.Samples.Length);
        Assert.AreEqual(short.MinValue, upsampled.Samples[ZERO]);
        Assert.AreEqual(short.MaxValue, upsampled.Samples[TWO]);

        var empty = PcmResampler.Resample([], RATE_48K, TWO, RATE_24K, TWO);
        Assert.AreEqual(ZERO, empty.Samples.Length);

        Assert.ThrowsExactly<ArgumentException>(() => PcmResampler.Resample([SAMPLE_LOW, SAMPLE_MID, SAMPLE_HIGH], RATE_48K, TWO, RATE_24K, TWO));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PcmResampler.Resample([SAMPLE_LOW], ZERO, ONE, RATE_24K, ONE));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PcmResampler.Resample([SAMPLE_LOW], RATE_48K, ONE, RATE_24K, ZERO));
    }

    private static MemoryStream _BuildStream(int width, int height, bool fullRange, byte[] framePixels)
    {
        var stream = new MemoryStream();
        stream.Write(Yuv420PlanarPacker.Header(width, height, FPS_NUM, FPS_DEN, fullRange));
        stream.Write(Yuv420PlanarPacker.FrameMarker);
        stream.Write(framePixels);
        stream.Position = ZERO;
        return stream;
    }
}
