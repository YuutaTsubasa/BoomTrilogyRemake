using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ObserverFailureChecks
{
    private sealed class Counter() : Simulation<int, int>(START)
    {
        public override int Advance(int state, int input) => state + input;
    }

    private const int START = 0, STEP = 1;

    [TestMethod]
    public void FailingListenerPreservesOriginalExceptionAndLaterCheckpoint()
    {
        var simulation = new Counter();
        var failure = new IOException();
        var saved = START;
        simulation.Changed += next =>
        {
            if (next == STEP)
                throw failure;
        };
        simulation.Changed += next => saved = next;
        Assert.AreSame(failure, Assert.ThrowsExactly<IOException>(() => simulation.Step(STEP)));
        Assert.AreEqual(STEP, saved);
        simulation.Step(STEP);
        Assert.AreEqual(STEP + STEP, saved);
    }

    [TestMethod]
    public void ErrorOrderMatchesTheNotificationSnapshot()
    {
        var simulation = new Counter();
        var first = new IOException();
        var second = new FormatException();
        var count = START;
        void Added(int next) => count += next;
        simulation.Changed += next =>
        {
            if (next == STEP)
            {
                simulation.Changed += Added;
                throw first;
            }
        };
        simulation.Changed += next =>
        {
            if (next == STEP)
                throw second;
        };
        simulation.Changed += Added;
        var errors = Assert.ThrowsExactly<AggregateException>(() => simulation.Step(STEP)).InnerExceptions;
        CollectionAssert.AreEqual(new Exception[] { first, second }, errors);
        Assert.AreEqual(STEP, count);
        simulation.Step(STEP);
        Assert.AreEqual(STEP + simulation.State + simulation.State, count);
    }
}
