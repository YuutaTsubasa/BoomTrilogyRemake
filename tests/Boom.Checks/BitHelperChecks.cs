using Boom.Remake.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class BitHelperChecks
{
    [TestMethod]
    public void CombinesBitMasks()
    {
        const uint FLAGS = 0b1010, MASK = 0b1100, BOTH = 0b1000, EITHER = 0b1110, DIFFERENT = 0b0110;
        const byte HIGH_NIBBLE = 0xf0, LOW_NIBBLE = 0x0f;
        Assert.AreEqual(BOTH, BitHelper.And(FLAGS, MASK));
        Assert.AreEqual(EITHER, BitHelper.Or(FLAGS, MASK));
        Assert.AreEqual(DIFFERENT, BitHelper.Xor(FLAGS, MASK));
        Assert.AreEqual(LOW_NIBBLE, BitHelper.Not(HIGH_NIBBLE));
    }

    [TestMethod]
    public void DistinguishesArithmeticAndLogicalShifts()
    {
        const int ONE_BIT = 1, NEXT_BIT = 2, ALL_SET = -1;
        Assert.AreEqual(NEXT_BIT, BitHelper.ShiftLeft(ONE_BIT, ONE_BIT));
        Assert.AreEqual(ALL_SET, BitHelper.ShiftRight(ALL_SET, ONE_BIT));
        Assert.AreEqual(int.MaxValue, BitHelper.ShiftRightUnsigned(ALL_SET, ONE_BIT));
    }
}
