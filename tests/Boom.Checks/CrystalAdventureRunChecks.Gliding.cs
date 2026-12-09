using System.Numerics;
using System.Text.Json;
using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class CrystalAdventureRunChecks
{
    [TestMethod]
    public void AGlidingActorCanSlowDescentUntilTheAbilityIsReleasedOrTheActorChanges()
    {
        const float FALLING = -4f, GRAVITY_SCALE = .5f, GLIDE_SPEED = 2f, NORMAL_NEXT = -3f;
        var slot = new SaveSlotFiles(_directory.FullName, CRYSTAL, SELECTED);
        var start = new PlanarMotion(Vector2.UnitY * EDGE, new(ZERO, FALLING), false);
        var profile = new PlanarActor(FLYER, TUNING, Glide: new(GRAVITY_SCALE, GLIDE_SPEED));
        var exits = GOAL with { Exit = _Bounds(EXIT_START, EXIT_END) };
        var run = new CrystalAdventureRun(start, TUNING, new([FLOOR]), BODY, slot, exits, [],
            actors: [profile, new(RUNNER, TUNING)]);
        var held = new PlanarMotionInput(ZERO, false, AbilityHeld: true);

        run.Step(held);
        Assert.AreEqual(-GLIDE_SPEED, run.Motion.Velocity.Y);
        run.Step(default);
        Assert.AreEqual(NORMAL_NEXT, run.Motion.Velocity.Y);
        run.Step(held);
        Assert.AreEqual(-GLIDE_SPEED, run.Motion.Velocity.Y);
        run.Step(held with { SwitchPressed = true });
        Assert.AreEqual(RUNNER, run.ActorName);
        Assert.AreEqual(NORMAL_NEXT, run.Motion.Velocity.Y);
    }
}
