using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class SaveQuestionChecks
{
    private const int LYRIC = 0, CRYSTAL = 1, ICE = 2, FIRST = 0, SECOND = 1, THIRD = 2;

    [TestMethod]
    [DataRow(LYRIC)]
    [DataRow(CRYSTAL)]
    [DataRow(ICE)]
    public void StartingAnEmptySlotRequiresAnExplicitYes(int game)
    {
        var slots = new TrilogyMenu(game, [FIRST, SECOND, THIRD], MenuPage.Slots);
        var prompt = slots.Apply(MenuInput.Confirm, true, false);
        Assert.AreEqual(FileQuestion.StartNew, prompt.Question);
        Assert.IsFalse(prompt.Yes);
        Assert.AreEqual(slots, prompt.Apply(MenuInput.Confirm, true, false));
        var yes = prompt.Apply(MenuInput.Previous, true, false);
        Assert.AreEqual(slots.Slot, yes.Slot);
        Assert.AreEqual(slots, yes.Apply(MenuInput.Back, true, false));
        Assert.AreEqual(slots, yes.Apply(MenuInput.Confirm, true, true));
        Assert.AreEqual(MenuPage.Play, yes.Apply(MenuInput.Confirm, true, false).Page);
    }

    [TestMethod]
    public void DeletingAnExistingSlotRequiresTwoDistinctYesAnswers()
    {
        var slots = new TrilogyMenu(CRYSTAL, [FIRST, SECOND, THIRD], MenuPage.Slots);
        Assert.AreEqual(slots, slots.Apply(MenuInput.Delete, true, false));
        var first = slots.Apply(MenuInput.Delete, true, true);
        Assert.AreEqual(FileQuestion.Delete, first.Question);
        Assert.IsFalse(first.Yes);
        var second = Yes(first);
        Assert.AreEqual(FileQuestion.ConfirmDeletion, second.Question);
        Assert.IsFalse(second.Yes);
        Assert.AreEqual(slots, second.Apply(MenuInput.Confirm, true, true));
        Assert.AreEqual(MenuPage.Closed, second.Apply(MenuInput.Close, true, true).Page);
        var remove = Yes(second);
        Assert.AreEqual(MenuPage.RemoveFile, remove.Page);
        Assert.AreEqual(SECOND, remove.Slot);
        Assert.AreEqual(remove, remove.Apply(MenuInput.Confirm, true, true));
        Assert.AreEqual(slots, remove.AfterRemoval());
        Assert.ThrowsExactly<InvalidOperationException>(() => slots.AfterRemoval());
        static TrilogyMenu Yes(TrilogyMenu menu) => menu.Apply(MenuInput.Next, true, true).Apply(MenuInput.Confirm, true, true);
    }
}
