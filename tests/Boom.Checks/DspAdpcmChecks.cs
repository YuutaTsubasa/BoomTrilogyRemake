using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class DspAdpcmChecks
{
    private const int COEFFICIENTS = 16, TWO_BLOCKS = 16, STEREO_FRAMES = 5, PAIR = 2, UNITY = 2048;
    private const int EMPTY_FRAMES = 0, RECENT = 0, OLDER = 1;
    private const int CLAMP_FRAMES = 4, ONE_FRAME = 1, FIRST_BLOCK = 14;
    private const string STEREO = "001201f83456a1b20000000000000000";
    private const string TWO_PREDICTORS = "00100000000000001010000000000000";
    private const string SATURATE = "0f78f10000000000", BAD_PREDICTOR = "8000000000000000";
    private const string HISTORY = "00df000000000000";
    private const short THREE_QUARTERS = 1536, ONE_QUARTER = 512;
    private static readonly short[] NEGATIVE_HISTORY = [-3, -3, -3, -3];
    private static readonly short[] SEPARATE_CHANNELS = [1, -2, 2, -16, 3, -12, 4, 2, 5, -10];
    private static readonly short[] CLAMPED = [short.MaxValue, short.MinValue, short.MinValue, short.MaxValue];

    [TestMethod]
    public void StereoUsesTwoByteInterleaveAndTrimsFinalBlock()
    {
        var result = DspAdpcmDecoder.Decode(Convert.FromHexString(STEREO), STEREO_FRAMES, new short[COEFFICIENTS], new short[COEFFICIENTS]);
        CollectionAssert.AreEqual(SEPARATE_CHANNELS, result);
    }

    [TestMethod]
    public void PredictorCarriesHistoryIntoTheNextBlock()
    {
        var coefficients = new short[COEFFICIENTS];
        coefficients[PAIR] = UNITY;
        var bytes = Convert.FromHexString(TWO_PREDICTORS);
        var lastByte = FIRST_BLOCK / PAIR;
        bytes[lastByte] = ONE_FRAME;
        var pcm = DspAdpcmDecoder.Decode(bytes, TWO_BLOCKS, coefficients);
        Assert.AreEqual((short)PAIR, pcm[FIRST_BLOCK]);
        Assert.AreEqual((short)PAIR, pcm[FIRST_BLOCK + ONE_FRAME]);
    }

    [TestMethod]
    public void LargeScaleSaturatesAtBothPcmLimits() =>
        CollectionAssert.AreEqual(CLAMPED, DspAdpcmDecoder.Decode(Convert.FromHexString(SATURATE), CLAMP_FRAMES, new short[COEFFICIENTS]));

    [TestMethod]
    public void NegativePredictionUsesBothPreviousSamples()
    {
        var coefficients = new short[COEFFICIENTS];
        coefficients[RECENT] = THREE_QUARTERS;
        coefficients[OLDER] = ONE_QUARTER;
        CollectionAssert.AreEqual(NEGATIVE_HISTORY, DspAdpcmDecoder.Decode(Convert.FromHexString(HISTORY), CLAMP_FRAMES, coefficients));
    }

    [TestMethod]
    public void MissingDataOrUnknownPredictorFails()
    {
        var coefficients = new short[COEFFICIENTS];
        Assert.ThrowsExactly<InvalidDataException>(() => DspAdpcmDecoder.Decode(ReadOnlyMemory<byte>.Empty, ONE_FRAME, coefficients));
        Assert.ThrowsExactly<InvalidDataException>(() => DspAdpcmDecoder.Decode(Convert.FromHexString(BAD_PREDICTOR), ONE_FRAME, coefficients));
        Assert.ThrowsExactly<ArgumentException>(() => DspAdpcmDecoder.Decode(ReadOnlyMemory<byte>.Empty, EMPTY_FRAMES));
        Assert.IsEmpty(DspAdpcmDecoder.Decode(ReadOnlyMemory<byte>.Empty, EMPTY_FRAMES, coefficients));
    }
}
