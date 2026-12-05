using System.Diagnostics.CodeAnalysis;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class SimulationChecks
{
    private sealed class Counter(int initial) : Simulation<int, int>(initial)
    {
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
    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP001", Justification = "leaving only aliases departing so the observer can unsubscribe it during a step; the using on departing owns it.")]
    public void DisposingDuringPublicationSkipsOnlyThatRegistration()
    {
        var counter = new Counter(RESTORED);
        var seen = new List<int>();
        IDisposable? leaving = null;
        using var transition = counter.Observe(_ => leaving!.Dispose());
        using var active = counter.Observe(seen.Add);
        using var departing = counter.Observe(seen.Add);
        leaving = departing;
        counter.Step(MOVEMENT);
        counter.Step(IDLE);
        CollectionAssert.AreEqual(new[] { MOVED, MOVED }, seen);
    }

    [TestMethod]
    public void DisposingACombinedCallbackSkipsTheRestOfThatRegistration()
    {
        var counter = new Counter(RESTORED);
        var seen = new List<int>();
        IDisposable? scene = null;
        Action<int> leave = _ => scene!.Dispose();
        scene = counter.Observe(leave + seen.Add);
        using var remaining = counter.Observe(seen.Add);
        counter.Step(MOVEMENT);
        scene.Dispose();
        counter.Step(MOVEMENT);
        CollectionAssert.AreEqual(new[] { MOVED, MOVED + MOVEMENT }, seen);
    }

    [TestMethod]
    public void AnExceptionLeavingTheObserverScopeReleasesTheCallback()
    {
        var counter = new Counter(RESTORED);
        var seen = new List<int>();
        Assert.ThrowsExactly<InvalidOperationException>(() =>
        {
            using var subscription = counter.Observe(next =>
            {
                seen.Add(next);
                if (next == MOVED)
                    throw new InvalidOperationException("Scene update interrupted.");
            });
            counter.Step(MOVEMENT);
        });
        counter.Step(MOVEMENT);
        Assert.AreEqual(MOVED + MOVEMENT, counter.State);
        CollectionAssert.AreEqual(new[] { MOVED }, seen);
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
