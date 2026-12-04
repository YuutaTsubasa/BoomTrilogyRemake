using System.Numerics;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class HandheldHintTriggerChecks
{
    private const float RADIUS = 3f, BODY_HEIGHT = 2f, GAP = .25f;
    private const long HOLD = 7, STEP = 1, ENTRY = 100, STAY = ENTRY + STEP;
    private const string FIRST = "sample-first", SECOND = "sample-next";

    [TestMethod]
    public void TouchesTheSidesAndBothEndsOfThePlayerHeight()
    {
        var trigger = new HandheldHintTrigger(RADIUS, HOLD);
        var feet = new Vector3(BODY_HEIGHT, RADIUS, -BODY_HEIGHT);
        var head = feet + Vector3.UnitY * BODY_HEIGHT;
        Assert.IsTrue(trigger.Contains(feet, BODY_HEIGHT, head + Vector3.UnitX * RADIUS));
        Assert.IsFalse(trigger.Contains(feet, BODY_HEIGHT, head + Vector3.UnitX * RADIUS + Vector3.UnitZ * GAP));
        Assert.IsTrue(trigger.Contains(feet, BODY_HEIGHT, head + Vector3.UnitY * RADIUS));
        Assert.IsFalse(trigger.Contains(feet, BODY_HEIGHT, head + Vector3.UnitY * (RADIUS + GAP)));
        Assert.IsTrue(trigger.Contains(feet, BODY_HEIGHT, feet - Vector3.UnitY * RADIUS));
        Assert.IsFalse(trigger.Contains(feet, BODY_HEIGHT, feet - Vector3.UnitY * (RADIUS + GAP)));
    }

    [TestMethod]
    public void RefreshesWhileInsideAndExpiresAtTheSavedDeadline()
    {
        var trigger = new HandheldHintTrigger(RADIUS, HOLD);
        var first = trigger.Advance(default, FIRST, ENTRY);
        Assert.AreEqual(new HandheldHintDisplay(FIRST, ENTRY + HOLD), first);
        var held = trigger.Advance(first, FIRST, STAY);
        Assert.AreEqual(new HandheldHintDisplay(FIRST, STAY + HOLD), held);
        Assert.AreEqual(held, trigger.Advance(held, null, held.Until - STEP));
        Assert.AreEqual(default(HandheldHintDisplay), trigger.Advance(held, null, held.Until));
        Assert.AreEqual(new HandheldHintDisplay(SECOND, held.Until + HOLD), trigger.Advance(held, SECOND, held.Until));
    }
}
