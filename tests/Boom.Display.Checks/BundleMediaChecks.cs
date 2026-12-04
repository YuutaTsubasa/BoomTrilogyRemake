using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;

namespace Boom.Display.Checks;

[TestClass]
public sealed unsafe class BundleMediaChecks
{
    private const string PICTURE = "fi.title.sonic-logo", SOUND = "fi.music.title", DUMMY = "dummy";
    private const string PICKUP_EVENT = "fi.sfx.ring.event", THEME_EVENT = "fi.music.title.event";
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
    public void EventsSharingOneWaveUseTheirOwnModeOnTheSdlStream()
    {
        const int SHORT_FRAMES = 5;
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var reader = new LocalBundleReader(_Bundle(SHORT_FRAMES));
        using var window = new PlayWindow(PICTURE, WIDTH, HEIGHT);
        var once = BundleMediaScreen.PlayEvent(window, reader, PICTURE, PICKUP_EVENT);
        Assert.AreEqual(PlaybackEnd.Completed, once.End);
        Assert.AreEqual((long)SHORT_FRAMES, once.QueuedFrames);

        var escape = new SDL_Event { key = new() { type = SDL_EventType.SDL_EVENT_KEY_DOWN,
            windowID = SDL_GetWindowID(window.Handle), scancode = SDL_Scancode.SDL_SCANCODE_ESCAPE } };
        Assert.IsTrue(SDL_PushEvent(&escape));
        var repeat = BundleMediaScreen.PlayEvent(window, reader, PICTURE, THEME_EVENT);
        Assert.AreEqual(PlaybackEnd.Skipped, repeat.End);
        Assert.IsGreaterThan((long)SHORT_FRAMES, repeat.QueuedFrames);
    }

    private string _Bundle(int frames = FRAMES)
    {
        const string LOCAL = "local", BUNDLE = "boom.assets.zip", INDEX = "catalog.json", LINKS = "recipes", RECIPE = ".asset.json";
        const string IMAGE = "png", AUDIO = "wav", PNG = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aY9sAAAAASUVORK5CYII=";
        const int VERSION = 1;
        var output = Path.Combine(_directory.FullName, BUNDLE);
        using var zip = ZipFile.Open(output, ZipArchiveMode.Create);
        using var wave = new MemoryStream();
        const string JSON = "json", ONCE = "once", REPEAT = "repeat", PARAMETERS = "parameters", WAVE_ID = "waveId";
        const int LOOP_START = 1, LOOP_END = 3;
        PcmWaveWriter.Write(wave, SAMPLE_RATE, MONO, new short[frames], new(LOOP_START, LOOP_END));
        var data = new[] { (id: PICTURE, format: IMAGE, bytes: Convert.FromBase64String(PNG)), (id: SOUND, format: AUDIO, bytes: wave.ToArray()),
            (id: PICKUP_EVENT, format: JSON, bytes: Event(ONCE)), (id: THEME_EVENT, format: JSON, bytes: Event(REPEAT)) };
        var recipes = data.Select(entry =>
        {
            var link = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, LINKS, entry.id + RECIPE)))!;
            if (entry.id == PICKUP_EVENT)
                link[PARAMETERS]![WAVE_ID] = SOUND;
            return link;
        }).ToArray();
        var items = data.Select(entry =>
        {
            const string DATA = "data/", DOT = ".";
            using var content = zip.CreateEntry(DATA + entry.id + DOT + entry.format).Open();
            content.Write(entry.bytes);
            return new { entry.id, entry.format, length = entry.bytes.Length, sha256 = Convert.ToHexString(SHA256.HashData(entry.bytes)) };
        }).ToArray();
        using var index = zip.CreateEntry(INDEX).Open();
        JsonSerializer.Serialize(index, new { version = VERSION, mode = LOCAL, recipes, items });
        return output;

        static byte[] Event(string mode)
        {
            const string BANK = "TestBank", SAMPLE = "TestTone";
            return JsonSerializer.SerializeToUtf8Bytes(new { waveId = SOUND, bank = BANK, sample = SAMPLE, mode });
        }
    }
}
