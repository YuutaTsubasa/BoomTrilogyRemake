using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;

namespace Boom.Display.Checks;

[TestClass]
public sealed unsafe partial class BundleMediaChecks
{
    private const string STAGE_ID = "test.planar-stage";
    private const string PICTURE = "fi.title.sonic-logo", SOUND = "fi.music.title", DUMMY = "dummy";
    private const int WIDTH = 192, HEIGHT = 108, SAMPLE_RATE = 8000, FRAMES = 4701, MONO = 1, PIXEL = 1;
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void ResizedWindowPlaysBundledMediaAndCanBeUsedAgain()
    {
        const string STAGE = "Stage";
        const int LARGE_WIDTH = 384, LARGE_HEIGHT = 216;
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var reader = new LocalBundleReader(_Bundle());
        using var window = new PlayWindow(PICTURE, WIDTH, HEIGHT);
        using var other = new PlayWindow(STAGE, WIDTH, HEIGHT);
        Assert.IsTrue(SDL_SetWindowSize(window.Handle, LARGE_WIDTH, LARGE_HEIGHT));
        Assert.IsTrue(SDL_SyncWindow(window.Handle));
        var escape = new SDL_Event { key = new() { type = SDL_EventType.SDL_EVENT_KEY_DOWN,
            windowID = SDL_GetWindowID(other.Handle), scancode = SDL_Scancode.SDL_SCANCODE_ESCAPE } };
        Assert.IsTrue(SDL_PushEvent(&escape));
        escape.key.windowID = SDL_GetWindowID(window.Handle);
        escape.key.repeat = true;
        Assert.IsTrue(SDL_PushEvent(&escape));
        var result = BundleMediaScreen.Play(window, reader, PICTURE, SOUND);
        Assert.AreEqual(new MediaPlayback(PIXEL, PIXEL, FRAMES, PlaybackEnd.Completed), result);
        Assert.IsFalse(window.Closed);
        Assert.IsTrue(window.Render(STAGE, (handle, renderer) =>
        {
            int width, height;
            Assert.IsTrue(SDL_GetWindowSize(handle, &width, &height));
            Assert.AreEqual(LARGE_WIDTH, width);
            Assert.AreEqual(LARGE_HEIGHT, height);
            return SDL_RenderPresent(renderer);
        }));
        escape.key.repeat = false;
        Assert.IsTrue(SDL_PushEvent(&escape));
        Assert.AreEqual(PlaybackEnd.Skipped, BundleMediaScreen.Play(window, reader, PICTURE, SOUND).End);
        Assert.IsFalse(window.Closed);
        var close = new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_QUIT };
        Assert.IsTrue(SDL_PushEvent(&close));
        var skipped = BundleMediaScreen.Play(window, reader, PICTURE, SOUND);
        Assert.AreEqual(PlaybackEnd.Closed, skipped.End);
        Assert.IsTrue(window.Closed);
    }

    [TestMethod]
    [DataRow(false, PlaybackEnd.Completed)]
    [DataRow(true, PlaybackEnd.Closed)]
    public void PlaybackClosesOnlyForItsWindow(bool ownsEvent, PlaybackEnd expected)
    {
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var reader = new LocalBundleReader(_Bundle());
        using var active = new PlayWindow(PICTURE, WIDTH, HEIGHT);
        using var other = new PlayWindow(SOUND, WIDTH, HEIGHT);
        var target = SDL_GetWindowID(ownsEvent ? active.Handle : other.Handle);
        var evt = new SDL_Event { window = new() { type = SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED, windowID = target } };
        Assert.IsTrue(SDL_PushEvent(&evt));
        Assert.AreEqual(expected, BundleMediaScreen.Play(active, reader, PICTURE, SOUND).End);
        Assert.AreEqual(expected == PlaybackEnd.Closed, active.Closed);
    }

    [TestMethod]
    public void MenuRejectsAMissingBundledStageBeforeOpeningAWindow()
    {
        const string MENU = "menu", FLAG = "--planar-stage-asset";
        var args = new[] { MENU, _Bundle(), _directory.FullName, FLAG, STAGE_ID };

        var error = Assert.ThrowsExactly<FileNotFoundException>(() => MenuCommands.Run(args, WIDTH, HEIGHT));
        StringAssert.Contains(error.Message, STAGE_ID);
    }

    [TestMethod]
    public void MenuRejectsAMalformedBundledStageBeforeOpeningAWindow()
    {
        const string MENU = "menu", FLAG = "--planar-stage-asset", MISSING_FIELDS = "{}";
        var args = new[] { MENU, _Bundle(MISSING_FIELDS), _directory.FullName, FLAG, STAGE_ID };

        Assert.ThrowsExactly<JsonException>(() => MenuCommands.Run(args, WIDTH, HEIGHT));
    }

    [TestMethod]
    public void DuplicateTreasureIdsAreRejected()
    {
        const string PICKUPS = "\"pickups\":";
        const string INSERT = """
            "treasures": [{"id":"same","bounds":{"min":{"x":0,"y":0},"max":{"x":1,"y":1}}},
                          {"id":"same","bounds":{"min":{"x":2,"y":0},"max":{"x":3,"y":1}}}],
            "pickups":
            """;
        var json = AUTHORED_STAGE.Replace(PICKUPS, INSERT, StringComparison.Ordinal);
        using var bundle = new LocalBundleReader(_Bundle(json));

        Assert.ThrowsExactly<InvalidDataException>(() => MenuCommands.LoadBundledStage(bundle, STAGE_ID));
    }

    [TestMethod]
    public void PlanarHudReportsLiveTreasureAndShieldState()
    {
        const string GAME = "crystal", PICKUPS = "\"pickups\":";
        const string INSERT = """
            "shields": [{"min":{"x":0,"y":0},"max":{"x":1,"y":1}}],
            "treasures": [{"id":"fixture","bounds":{"min":{"x":0,"y":0},"max":{"x":1,"y":1}}}],
            "pickups":
            """;
        const string INITIAL = "Rings 0   Treasures 0/1", PICKED_UP = "Rings 1   Treasures 1/1", SHIELD = "Shield active";
        const int FIRST = 0;
        var json = AUTHORED_STAGE.Replace(PICKUPS, INSERT, StringComparison.Ordinal);
        using var bundle = new LocalBundleReader(_Bundle(json));
        var stage = MenuCommands.LoadBundledStage(bundle, STAGE_ID);
        var run = stage.Start(new SaveSlotFiles(_directory.FullName, GAME, FIRST));

        CollectionAssert.AreEqual(new[] { INITIAL }, PlanarHud.Lines(run, stage.TreasureCount));
        run.Step(default);
        CollectionAssert.AreEqual(new[] { PICKED_UP, SHIELD }, PlanarHud.Lines(run, stage.TreasureCount));
    }

    [TestMethod]
    [DataRow("0", false)]
    [DataRow("5", true)]
    public void AuthoredDepthSelectsSpawnSupportInItsCollisionLayer(string depth, bool grounded)
    {
        const string SPAWN = "\"spawn\": {\"x\": 0, \"y\": 0}", HIGH_SPAWN = "\"spawn\": {\"x\": 0, \"y\": 1}";
        const string PICKUPS = "\"pickups\":", DEPTH = "DEPTH_VALUE", GAME = "crystal";
        const int FIRST = 0;
        const string INSERT = """
            "collisionDepth": DEPTH_VALUE,
            "collisionLayers": [
              {"min":{"x":-2,"y":0},"max":{"x":2,"y":3},"minDepth":0,"maxDepth":0,
               "edges":[{"start":{"x":-2,"y":0},"end":{"x":2,"y":0},"normal":{"x":0,"y":1}}]},
              {"min":{"x":-2,"y":0},"max":{"x":2,"y":3},"minDepth":5,"maxDepth":5,
               "edges":[{"start":{"x":-2,"y":1},"end":{"x":2,"y":1},"normal":{"x":0,"y":1}}]}
            ],
            "pickups":
            """;
        var json = AUTHORED_STAGE.Replace(SPAWN, HIGH_SPAWN, StringComparison.Ordinal)
            .Replace(PICKUPS, INSERT.Replace(DEPTH, depth, StringComparison.Ordinal), StringComparison.Ordinal);
        using var bundle = new LocalBundleReader(_Bundle(json));

        var stage = MenuCommands.LoadBundledStage(bundle, STAGE_ID);
        var run = stage.Start(new SaveSlotFiles(_directory.FullName, GAME, FIRST));

        Assert.AreEqual(grounded, run.Motion.Grounded);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AuthoredPassageDepthRequiresCollisionLayers(bool layered)
    {
        const string PICKUPS = "\"pickups\":", GAME = "crystal";
        const int FIRST = 0;
        const float ARRIVAL_DEPTH = 5f;
        const string PASSAGE = """
            "passages": [{"entrance":{"min":{"x":0,"y":0},"max":{"x":1,"y":1}},
                          "destination":{"x":0,"y":0},"entranceDepth":0,"destinationDepth":5}],
            "pickups":
            """;
        const string LAYERS = """
            "collisionDepth": 0,
            "collisionLayers": [
              {"min":{"x":-2,"y":0},"max":{"x":2,"y":3},"minDepth":0,"maxDepth":5,
               "edges":[{"start":{"x":-2,"y":0},"end":{"x":2,"y":0},"normal":{"x":0,"y":1}}]}
            ],
            """;
        var json = AUTHORED_STAGE.Replace(PICKUPS, layered ? LAYERS + PASSAGE : PASSAGE, StringComparison.Ordinal);
        using var bundle = new LocalBundleReader(_Bundle(json));
        if (!layered)
        {
            Assert.ThrowsExactly<InvalidDataException>(() => MenuCommands.LoadBundledStage(bundle, STAGE_ID));
            return;
        }

        var stage = MenuCommands.LoadBundledStage(bundle, STAGE_ID);
        var run = stage.Start(new SaveSlotFiles(_directory.FullName, GAME, FIRST));
        var entrance = stage.PassageEntrances().Single();
        Assert.IsTrue(entrance.Allows(run.ActorName, run.Motion.Depth));

        run.Step(default(PlanarMotionInput) with { InteractPressed = true });

        Assert.AreEqual(ARRIVAL_DEPTH, run.Motion.Depth);
        Assert.IsFalse(entrance.Allows(run.ActorName, run.Motion.Depth));
    }

    [TestMethod]
    public void CaptureRejectsABundledStageWithoutASceneReference()
    {
        const string OUTPUT = "capture.png";
        var bundle = _Bundle(AUTHORED_STAGE);
        var output = Path.Combine(_directory.FullName, OUTPUT);

        Assert.ThrowsExactly<InvalidDataException>(() => StaticSceneCapture.RunBundledStage(bundle, STAGE_ID, output));
        Assert.IsFalse(File.Exists(output));
    }

    private string _Bundle(string? stage = null, string stageId = STAGE_ID)
    {
        const string LOCAL = "local", BUNDLE = "boom.boomassets", INDEX = "catalog.json", LINKS = "recipes", RECIPE = ".asset.json";
        const string IMAGE = "png", AUDIO = "wav", JSON = "json", PNG = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aY9sAAAAASUVORK5CYII=";
        const int VERSION = 1;
        var output = Path.Combine(_directory.FullName, BUNDLE);
        using var zip = ZipFile.Open(output, ZipArchiveMode.Create);
        using var wave = new MemoryStream();
        PcmWaveWriter.Write(wave, SAMPLE_RATE, MONO, new short[FRAMES]);
        var data = new[] { (id: PICTURE, format: IMAGE, bytes: Convert.FromBase64String(PNG)), (id: SOUND, format: AUDIO, bytes: wave.ToArray()) };
        var ids = data.Select(entry => entry.id);
        if (stage != null && stageId == MenuCommands.BEACH_STAGE)
            ids = ids.Append(stageId);

        var recipes = ids.Select(id => JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, LINKS, id + RECIPE)))).ToArray();
        var contents = stage is null ? data : [.. data, (stageId, JSON, System.Text.Encoding.UTF8.GetBytes(stage))];
        var items = contents.Select(entry =>
        {
            const string DATA = "data/", DOT = ".";
            using var content = zip.CreateEntry(DATA + entry.id + DOT + entry.format).Open();
            content.Write(entry.bytes);
            return new { entry.id, entry.format, length = entry.bytes.Length, sha256 = Convert.ToHexString(SHA256.HashData(entry.bytes)) };
        }).ToArray();
        using var index = zip.CreateEntry(INDEX).Open();
        JsonSerializer.Serialize(index, new { version = VERSION, mode = LOCAL, recipes, items });
        return output;
    }
}
