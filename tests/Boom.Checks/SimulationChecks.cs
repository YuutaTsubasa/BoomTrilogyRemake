using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class SimulationChecks
{
    private sealed class Counter(int initial) : Simulation<int, int>
    {
        public override int State { get; protected set; } = initial;
        public override int Advance(int state, int input) => checked(state + input);
    }

    private const int RESTORED = 19, MOVEMENT = 3, IDLE = 0, MOVED = RESTORED + MOVEMENT;

    [TestMethod]
    public void SteppingPublishesOnceAfterCommitIncludingIdleInput()
    {
        var counter = new Counter(RESTORED);
        var seen = new List<int>();
        void Observe(int next)
        {
            Assert.AreEqual(next, counter.State);
            seen.Add(next);
        }
        counter.Changed += Observe;
        Assert.AreEqual(MOVED, counter.Advance(RESTORED, MOVEMENT));
        Assert.AreEqual(RESTORED, counter.State);
        counter.Step(MOVEMENT);
        counter.Step(IDLE);
        counter.Changed -= Observe;
        counter.Step(MOVEMENT);
        CollectionAssert.AreEqual(new[] { MOVED, MOVED }, seen);
        Assert.AreEqual(MOVED + MOVEMENT, counter.State);
    }

    [TestMethod]
    public void FailedAdvancePreservesStateAndSendsNoNotification()
    {
        var counter = new Counter(int.MaxValue);
        var called = false;
        counter.Changed += _ => called = true;
        Assert.ThrowsExactly<OverflowException>(() => counter.Step(MOVEMENT));
        Assert.AreEqual(int.MaxValue, counter.State);
        Assert.IsFalse(called);
    }
}
