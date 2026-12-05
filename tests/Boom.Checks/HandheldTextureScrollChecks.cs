using System.Buffers.Binary;
using System.Numerics;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldTextureScrollChecks
{
    private const string CONTINUOUS_U = "030000C03F00000000000000400000000000000000000000000000000000000000000000";
    private const string STEPPED_V = "03000000BF000080400000803F0000000000000000000000000000000000000000000100";
    private const int VERSION = 0, SPEED = 1, STEPS = 5, LIMIT = 9, DELAY_MIN = 13, DELAY_MAX = 17, PLAY_TIME = 21;
    private const int MODE = 33, CHANNEL = 34, FLAGS = 35;
    private const byte U = 0, UNSUPPORTED = 2;
    private const float START = 0f, EARLY = .125f, U_EARLY = .1875f, V_EARLY = .75f, SECOND = 1f, U_SECOND = 1.5f, V_SECOND = .5f;
    private const float BEFORE = -.25f, U_BEFORE = 1.625f, FULL_CYCLE = 4f;
    private const double U_HERTZ = .75, V_HERTZ = .5;

    [TestMethod]
    public void WrapsBothAxesBeforeQuantizing()
    {
        var motion = HandheldTextureScroll.Read([Convert.FromHexString(CONTINUOUS_U), Convert.FromHexString(STEPPED_V)]);
        Assert.IsTrue(motion.ScrollsHorizontally);
        Assert.AreEqual(new Vector2(U_EARLY, V_EARLY), motion.At(EARLY));
        Assert.AreEqual(new Vector2(U_SECOND, V_SECOND), motion.At(SECOND));
        Assert.AreEqual(new Vector2(U_BEFORE, START), motion.At(BEFORE));
        Assert.AreEqual(Vector2.Zero, motion.At(FULL_CYCLE));
    }

    [TestMethod]
    public void ReportsThePositiveRepeatRateOfEachActiveAxis()
    {
        var u = Convert.FromHexString(CONTINUOUS_U);
        var v = Convert.FromHexString(STEPPED_V);
        CollectionAssert.AreEqual(new[] { U_HERTZ, V_HERTZ }, HandheldTextureScroll.Read([u, v]).CyclesPerSecond.ToArray());
        CollectionAssert.AreEqual(new[] { V_HERTZ }, HandheldTextureScroll.Read([v]).CyclesPerSecond.ToArray());
        Assert.IsEmpty(default(HandheldTextureScroll).CyclesPerSecond.ToArray());
    }

    [TestMethod]
    public void ReplacesOnlyTheAxisNamedByEachValidChannel()
    {
        var v = Convert.FromHexString(STEPPED_V);
        Assert.IsFalse(HandheldTextureScroll.Read([v]).ScrollsHorizontally);
        var replacement = (byte[])v.Clone();
        replacement[CHANNEL] = U;
        var motion = HandheldTextureScroll.Read([Convert.FromHexString(CONTINUOUS_U), v, replacement]);
        Assert.AreEqual(new Vector2(V_EARLY), motion.At(EARLY));
    }

    [TestMethod]
    public void UnsupportedAndInvalidChannelsLeaveAnExistingAxisUntouched()
    {
        var u = Convert.FromHexString(CONTINUOUS_U);
        var expected = HandheldTextureScroll.Read([u]);
        void Unchanged(byte[] channel) => Assert.AreEqual(expected, HandheldTextureScroll.Read([u, channel]));
        Unchanged([]);
        Array.ForEach(new[] { VERSION, MODE, CHANNEL, FLAGS }, at =>
        {
            var bytes = Convert.FromHexString(STEPPED_V);
            bytes[at] = UNSUPPORTED;
            Unchanged(bytes);
        });
        void UnsupportedNumber(int at, float value)
        {
            var bytes = Convert.FromHexString(STEPPED_V);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(at), value);
            Unchanged(bytes);
        }

        Array.ForEach(new[] { SPEED, STEPS, LIMIT }, at => UnsupportedNumber(at, float.NaN));
        Array.ForEach(new[] { DELAY_MIN, DELAY_MAX, PLAY_TIME }, at => UnsupportedNumber(at, SECOND));
        UnsupportedNumber(SPEED, START);
        UnsupportedNumber(LIMIT, START);
    }
}
