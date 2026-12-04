using System.Runtime.CompilerServices;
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
    [DataRow(2)]
    [DataRow(3)]
    public void StableListenersReceiveEveryStepWithoutAllocating(int listeners)
    {
        const int TICKS = 1000;
        var simulation = new Counter();
        var notifications = START;
        Action<int> observer = _ => notifications++;
        Array.ForEach(new int[listeners], _ => simulation.Changed += observer);
        var inputs = new int[TICKS];
        Action<int> step = simulation.Step;
        Array.ForEach(inputs, step);
        notifications = START;
        var before = GC.GetAllocatedBytesForCurrentThread();
        Array.ForEach(inputs, step);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(TICKS * listeners, notifications);
        Assert.AreEqual((long)START, bytes);
    }

    [TestMethod]
    public void RemovedObserverCanBeCollectedWhileSimulationIsAlive()
    {
        var simulation = new Counter();
        simulation.Changed += static _ => { };
        var removed = SubscribeAndRemove(simulation);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.IsFalse(removed.IsAlive);
        GC.KeepAlive(simulation);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference SubscribeAndRemove(Counter source)
        {
            var values = new List<int>();
            source.Changed += values.Add;
            source.Step(STEP);
            source.Changed -= values.Add;
            return new WeakReference(values);
        }
    }

    [TestMethod]
    public void CombinedSceneCallbacksSaveTheCommittedTickEvenWhenEarlierCallbacksFail()
    {
        var simulation = new Counter();
        var screenError = new IOException();
        var audioError = new FormatException();
        var saved = START;
        Action<int> screen = next =>
        {
            if (next == STEP)
                throw screenError;
        };
        Action<int> audio = next =>
        {
            if (next == STEP)
                throw audioError;
        };
        Action<int> checkpoint = next => saved = next;
        using var scene = simulation.Observe(screen + audio + checkpoint);
        var failures = Assert.ThrowsExactly<AggregateException>(() => simulation.Step(STEP)).InnerExceptions;
        CollectionAssert.AreEqual(new Exception[] { screenError, audioError }, failures);
        Assert.AreEqual(STEP, simulation.State);
        Assert.AreEqual(simulation.State, saved);
        simulation.Step(STEP);
        Assert.AreEqual(STEP + STEP, saved);
    }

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
