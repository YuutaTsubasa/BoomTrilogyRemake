using System.Numerics;
using Boom.Remake.Engine;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class PlanarPreviewCameraChecks
{
    private const float ZERO = 0f, HALF = .5f, WORLD_WIDTH = 100f, WORLD_HEIGHT = 20f, CAMERA_HEIGHT = 9f;
    private static readonly Vector2 SCREEN = new(PlanarPreviewCamera.WIDTH, PlanarPreviewCamera.HEIGHT);
    private static readonly PlanarTriggerBounds WORLD = new(Vector2.Zero, new(WORLD_WIDTH, WORLD_HEIGHT));

    [TestMethod]
    public void CameraFollowsTheActorAndClampsAtBothEndsOfAWideLevel()
    {
        const float CENTER_X = 50f, CENTER_Y = 10f, FRAME_WIDTH = 16f;
        var camera = PlanarPreviewCamera.Create(WORLD, CAMERA_HEIGHT);
        var focus = new Vector2(CENTER_X, CENTER_Y);
        var middle = camera.Follow(focus);

        Assert.AreEqual(new Vector2(FRAME_WIDTH, CAMERA_HEIGHT), middle.Size);
        Assert.AreEqual(SCREEN * HALF, middle.Project(focus));
        Assert.AreEqual(Vector2.Zero, camera.Follow(Vector2.Zero).Min);
        Assert.AreEqual(new Vector2(WORLD_WIDTH - FRAME_WIDTH, WORLD_HEIGHT - CAMERA_HEIGHT), camera.Follow(WORLD.Max).Min);
    }

    [TestMethod]
    public void TheOverviewKeepsItsProjectionAsTheActorMoves()
    {
        var camera = PlanarPreviewCamera.Create(WORLD, null);
        var a = camera.Follow(WORLD.Min);
        var b = camera.Follow(WORLD.Max);

        Assert.AreEqual(a, b);
        Assert.AreEqual(new Vector2(ZERO, SCREEN.Y * HALF), a.Project(new(ZERO, WORLD_HEIGHT * HALF)));
    }

    [TestMethod]
    public void ANarrowLevelCentersTheVisibleRegionInsideTheWideViewport()
    {
        const float NARROW = 4f;
        var bounds = new PlanarTriggerBounds(new(-NARROW, ZERO), new(ZERO, WORLD_HEIGHT));
        var camera = PlanarPreviewCamera.Create(bounds, CAMERA_HEIGHT);
        var focus = new Vector2(-NARROW * HALF, CAMERA_HEIGHT * HALF);
        var frame = camera.Follow(focus);

        Assert.AreEqual(bounds.Min, frame.Min);
        Assert.AreEqual(SCREEN * HALF, frame.Project(focus));
        Assert.IsGreaterThan(ZERO, frame.Margin.X);
        var clip = camera.Clip();
        Assert.AreEqual((int)frame.Margin.X, clip.x);
        Assert.AreEqual((int)(NARROW * frame.Scale), clip.w);
        Assert.AreEqual(PlanarPreviewCamera.HEIGHT, clip.h);
    }

    [TestMethod]
    public void AnExtremeZoomCannotOverflowTheWorldProjection()
    {
        const float TOO_SMALL = 1e-35f;
        Assert.IsFalse(PlanarPreviewCamera.Create(WORLD, TOO_SMALL).Valid);
    }

    [TestMethod]
    public void AnUnrepresentableOffStagePointIsNotPassedToTheRenderer()
    {
        const float HEIGHT = 1e-34f, WIDTH = 4f;
        var bounds = new PlanarTriggerBounds(Vector2.Zero, new(WIDTH, WORLD_HEIGHT));
        var camera = PlanarPreviewCamera.Create(bounds, HEIGHT);
        Assert.IsTrue(camera.Valid);

        var frame = camera.Follow(Vector2.Zero);
        Assert.IsTrue(frame.TryProject(Vector2.Zero, out var screen));
        Assert.AreEqual(PlanarPreviewCamera.HEIGHT, screen.Y);
        Assert.IsFalse(frame.TryProject(new(WORLD_WIDTH, ZERO), out _));
    }
}
