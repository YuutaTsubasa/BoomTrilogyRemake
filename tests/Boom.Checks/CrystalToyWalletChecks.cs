using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CrystalToyWalletChecks
{
    private const int EMPTY = 0, ONE = 1, TWO = 2, REGULAR = 60, ALL = 61;

    [TestMethod]
    public void PurchasesRequireATokenAndStopAtTheLastRegularToy()
    {
        var empty = CrystalToyWallet.Empty;
        Assert.AreEqual(empty, empty.Buy());
        var first = empty.Earn(TWO).Buy();
        Assert.AreEqual(new CrystalToyWallet(ONE, ONE, false), first);
        Assert.AreEqual(new CrystalToyWallet(EMPTY, TWO, false), first.Buy());
        Assert.AreEqual(REGULAR, first.Earn(int.MaxValue).Tokens);
        var full = first with { RegularToys = REGULAR };
        Assert.AreEqual(full, full.Buy());
        Assert.AreEqual(ALL, (full with { SpecialToy = true }).CompletionCount);
    }
}
