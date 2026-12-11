using System.Text;
using System.Numerics;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Display.Scene;
using Boom.Remake.Display.Hud;
using Boom.Remake.Engine;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;

namespace Boom.Display.Checks;

public sealed partial class StaticSceneCaptureChecks
{
    [TestMethod]
    public void CollectingOneRingHidesOnlyItsNamedPlacementInThePlayFrame()
    {
        const string NEAR_RING = "near-ring", FAR_RING = "far-ring", GAME = "crystal", STAGE = "beach";
        using var bundle = new LocalBundleReader(_PackScene(path => _WriteFramingScene(path, LONG_EDGE, LONG_EDGE)));
        var source = StaticGlbScene.Read(ID, bundle.Read(ID));
        var placement = source.Placements[FIRST];
        var scene = source with { Placements = [placement with { Name = NEAR_RING },
            placement with { Name = FAR_RING, Transform = Matrix4x4.CreateTranslation(Vector3.UnitX * LONG_EDGE) }, placement with { Name = null }] };
        var near = new PlanarTriggerBounds(-Vector2.One, Vector2.One);
        var far = new PlanarTriggerBounds(Vector2.One * LONG_EDGE, Vector2.One * OUTLIER);
        var stage = new PlanarStageDefinition(SECOND, Vector2.Zero, near, new(HALF_FACTOR, FULL_FACTOR, SHORT_EDGE, HALF_FACTOR),
            new(FULL_FACTOR, FULL_FACTOR, FULL_FACTOR, FULL_FACTOR, FULL_FACTOR), new(STAGE, far, FIRST, SECOND),
            [], [near, far], PickupNodes: [NEAR_RING, FAR_RING]);
        var frame = new PlanarSceneFrame(stage, scene);
        var run = stage.Start(new(_directory.FullName, GAME, SECOND));
        var all = StaticSceneVisuals.Build(scene).Instances;
        CollectionAssert.AreEqual(all, frame.Scenery(run).ToArray());
        run.Step(default);
        Assert.AreEqual(SECOND, run.Rings);
        CollectionAssert.AreEqual(all[SECOND..], frame.Scenery(run).ToArray());
        CollectionAssert.AreEqual(all, StaticSceneVisuals.Build(scene).Instances);
    }

    [TestMethod]
    [DoNotParallelize]
    [DataRow(0f, "Runner")]
    [DataRow(4194304f, "Walker")]
    public unsafe void APlanarSceneDrawsThePlayerAndReturnsTheWindowAfterClearing(float depth, string secondRouteActor)
    {
        const string GAME = "crystal", TITLE = "Planar Vulkan stage";
        const string ROUTE_ACTOR_TOKEN = "SECOND_ROUTE_ACTOR", WALKER = "Walker", RUNNER = "Runner", UNLISTED = "Unlisted";
        const int CRYSTAL = 1, SLOT = 1, PERCENT = 2, WIDTH = 320, HEIGHT = 240, MARKER_OFFSET = 63, OUTER_MARKER_OFFSET = 99;
        const int HUD_COLUMN = 8, HUD_ROW = 37, HUD_CELL = 8, HUD_EM = 10, HUD_COLUMNS = 1, HUD_ADVANCE = 4;
        const string REPLACEMENT = "?";
        const string JSON = """
            {
              "version": 1, "spawn": {"x": 0, "y": 0}, "sceneAsset": "sc.scene.fixture",
              "view": {"min": {"x": -1.4, "y": -2}, "max": {"x": 1.4, "y": 2}}, "cameraHeight": 2,
              "body": {"radius": 0.25, "height": 1, "groundSnap": 0.1, "walkableNormal": 0.5},
              "tuning": {"speed": 6, "acceleration": 60, "gravity": 60, "terminalSpeed": 8, "jumpSpeed": 12},
              "goal": {"stageId": "fixture", "exit": {"min": {"x": -0.2, "y": 0}, "max": {"x": 0.2, "y": 0.1}}, "targetRings": 0, "targetTicks": 6},
              "terrain": [{"start": {"x": -4, "y": 0}, "end": {"x": 4, "y": 0}, "normal": {"x": 0, "y": 1}}],
              "actors": [{"name": "Walker", "tuning": {"speed": 6, "acceleration": 60, "gravity": 60, "terminalSpeed": 8, "jumpSpeed": 12}},
                         {"name": "Runner", "tuning": {"speed": 6, "acceleration": 60, "gravity": 60, "terminalSpeed": 8, "jumpSpeed": 12}}],
              "passages": [{"entrance": {"min": {"x": 0.6, "y": 0.4}, "max": {"x": 0.8, "y": 0.6}},
                "destination": {"x": 2, "y": 0}, "requiredActor": "Runner", "useAbility": true},
                {"entrance": {"min": {"x": 0.6, "y": 0.4}, "max": {"x": 0.8, "y": 0.6}},
                 "destination": {"x": 3, "y": 0}, "requiredActor": "SECOND_ROUTE_ACTOR", "useAbility": true}],
              "launchPads": [{"trigger": {"min": {"x": -1.2, "y": 0.4}, "max": {"x": -1.05, "y": 0.6}}, "velocity": {"x": 0, "y": 6}}],
              "treasures": [{"id": "fixture-chest", "bounds": {"min": {"x": 1.05, "y": 0.4}, "max": {"x": 1.2, "y": 0.6}}}],
              "pickups": [{"min": {"x": -0.8, "y": 0.4}, "max": {"x": -0.6, "y": 0.6}}]
            }
            """;
        var driver = Environment.GetEnvironmentVariable(VIDEO);
        if (string.IsNullOrEmpty(driver))
            Assert.Inconclusive(NO_DRIVER);

        var previous = SDL_GetHint(SDL_HINT_VIDEO_DRIVER);
        var priority = SDL_HintPriority.SDL_HINT_OVERRIDE;
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, driver, priority));
        try
        {
            var json = JSON.Replace(ROUTE_ACTOR_TOKEN, secondRouteActor, StringComparison.Ordinal);
            using var stageData = new MemoryStream(Encoding.UTF8.GetBytes(json));
            var stage = PlanarStageDefinition.Read(stageData);
            using var bundle = new LocalBundleReader(_PackScene(path => _WriteFramingScene(path, LONG_EDGE, LONG_EDGE, depth)));
            using var window = new PlayWindow(TITLE, WIDTH, HEIGHT, SDL_WindowFlags.SDL_WINDOW_HIDDEN);
            var slot = new SaveSlotFiles(_directory.FullName, GAME, SLOT);
            var frame = new PlanarSceneFrame(stage, StaticGlbScene.Read(ID, bundle.Read(ID)));
            using var offscreen = new VulkanDevice(null);
            using var renderer = new SceneRenderer(offscreen, frame.Geometry);
            var atlas = Enumerable.Repeat(byte.MaxValue, HUD_CELL * HUD_CELL * RGBA).ToArray();
            using var hud = new HudRenderer(offscreen, new(new(HUD_EM, HUD_CELL, HUD_COLUMNS, REPLACEMENT, [HUD_ADVANCE]), HUD_CELL, HUD_CELL, atlas));
            var run = stage.Start(slot);
            var bare = SceneCapture.Rgba(offscreen, WIDTH, HEIGHT, (commands, image, w, h) => frame.Draw(renderer, commands, image, w, h, run));
            Assert.IsTrue(_HasRgb(bare.AsSpan(HUD_ROW * WIDTH * RGBA, WIDTH * RGBA), HUD_COLUMN, OFF, OFF, OFF));

            var pixels = SceneCapture.Rgba(offscreen, WIDTH, HEIGHT, (commands, image, w, h) =>
            {
                frame.Draw(renderer, commands, image, w, h, run);
                hud.Render(commands, image, w, h, PlanarHud.Quads(hud.Font, run, stage.TreasureCount, WIDTH, HEIGHT));
            });
            var middleRow = pixels.AsSpan(HEIGHT / HALF * WIDTH * RGBA, WIDTH * RGBA);
            var avatar = PlanarStageView.PLAYER;
            var ring = PlanarStageView.PICKUP;
            var treasure = PlanarStageView.TREASURE;
            var launch = PlanarStageView.LAUNCH;
            var entrance = stage.PassageEntrances().Single();
            Assert.IsTrue(entrance.Allows(RUNNER));
            Assert.IsFalse(entrance.Allows(UNLISTED));
            var passage = secondRouteActor == WALKER ? PlanarStageView.PASSAGE : PlanarStageView.LOCKED_PASSAGE;
            Assert.IsTrue(_HasRgb(middleRow, WIDTH / HALF, avatar.r, avatar.g, avatar.b));
            Assert.IsTrue(_HasRgb(middleRow, WIDTH / HALF - MARKER_OFFSET, ring.r, ring.g, ring.b));
            Assert.IsTrue(_HasRgb(middleRow, WIDTH / HALF + MARKER_OFFSET, passage.r, passage.g, passage.b));
            Assert.IsTrue(_HasRgb(middleRow, WIDTH / HALF + OUTER_MARKER_OFFSET, treasure.r, treasure.g, treasure.b));
            Assert.IsTrue(_HasRgb(pixels.AsSpan(FIRST, WIDTH * RGBA), WIDTH / HALF, OFF, OFF, OFF));
            Assert.IsTrue(_HasRgb(middleRow, WIDTH / HALF - OUTER_MARKER_OFFSET, launch.r, launch.g, launch.b));
            var hudRow = pixels.AsSpan(HUD_ROW * WIDTH * RGBA, WIDTH * RGBA);
            Assert.IsTrue(_HasRgb(hudRow, HUD_COLUMN, byte.MaxValue, byte.MaxValue, byte.MaxValue));

            var selection = new TrilogyMenu(CRYSTAL, [FIRST, SLOT, FIRST], MenuPage.Slots);
            Assert.AreEqual(MenuPlayEnd.ReturnToFiles, MenuCommands.PlaySelection(window, bundle, _directory.FullName, selection, stage));
            Assert.AreEqual(PERCENT, SaveCardProgress.Read(slot)?.Percent);
            Assert.IsFalse(window.Closed);
            Assert.IsTrue(window.Render(TITLE, (_, target) => SDL_RenderClear(target) && SDL_RenderPresent(target)));
        }
        finally
        {
            if (previous is null)
                SDL_ResetHint(SDL_HINT_VIDEO_DRIVER);
            else
                SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, previous, priority);
        }
    }
}
