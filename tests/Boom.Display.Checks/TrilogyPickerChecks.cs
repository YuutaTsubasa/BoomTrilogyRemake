using System.Diagnostics;
using System.Text.Json.Nodes;
using Boom.Checks;
using Boom.Remake.Assets;
using Boom.Remake.Display;
using Boom.Remake.Engine;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;

namespace Boom.Display.Checks;

[TestClass]
public sealed unsafe partial class TrilogyPickerChecks
{
    private const string MENU = "menu", LINKS = "links", SHARE = "share.json", PATTERN = "*.asset.json", ID = "id", FORMAT = "format", PNG = "png";
    private const string BUNDLE = "menu.assets.zip", PACK = "pack-local", TOOL = "Boom.AssetLinks.dll", DUMMY = "dummy";
    private const int WIDTH = 384, HEIGHT = 216, ATLAS_WIDTH = 1024, ATLAS_HEIGHT = 512, FIRST = 0, OK = 0, RATE = 8000, MONO = 1, FRAMES = 16;
    private const string DOT = ".";
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void FreshLinuxProfileReadsDefaultSlotsIndependentlyOfTheLaunchDirectory()
    {
        const string LINUX_REQUIRED = "This test exercises the Linux XDG data directory.";
        const string APP = "BoomTriedRemake", SAVES = "saves", SLOT = "crystal-2.json";
        const string LAUNCH = "launcher", PROFILE = "profile", SAVE_CONTENT = "{}";
        const string EMPTY = "empty", OCCUPIED = "occupied", FRESH = "fresh", RESUMED = "resumed";
        const string DOTNET = "dotnet", DATA_HOME = "XDG_DATA_HOME", VIDEO = "SDL_VIDEO_DRIVER", AUDIO = "SDL_AUDIO_DRIVER";
        const string PLAYER = "Boom.Player.dll", PREVIEW = "menu-preview", GAME = "sc", SLOTS = "slots", SECOND_SLOT = "2";
        if (!OperatingSystem.IsLinux())
            Assert.Inconclusive(LINUX_REQUIRED);

        var launch = _directory.CreateSubdirectory(LAUNCH).FullName;
        var data = Path.Combine(_directory.FullName, PROFILE);
        var old = Directory.CreateDirectory(Path.Combine(launch, APP, SAVES)).FullName;
        File.WriteAllText(Path.Combine(old, SLOT), SAVE_CONTENT);
        var bundle = _Pack();
        var empty = Preview(EMPTY, data);
        var occupied = Preview(OCCUPIED, old);
        Assert.IsFalse(empty.SequenceEqual(occupied));
        CollectionAssert.AreEqual(empty, Preview(FRESH));
        Assert.IsFalse(Directory.Exists(data));
        var saves = Directory.CreateDirectory(Path.Combine(data, APP, SAVES)).FullName;
        File.Move(Path.Combine(old, SLOT), Path.Combine(saves, SLOT));
        CollectionAssert.AreEqual(occupied, Preview(RESUMED));

        byte[] Preview(string name, params string[] directory)
        {
            var start = new ProcessStartInfo(DOTNET) { WorkingDirectory = launch };
            start.Environment[DATA_HOME] = data;
            start.Environment[VIDEO] = DUMMY;
            start.Environment[AUDIO] = DUMMY;
            var output = Path.Combine(launch, name + DOT + PNG);
            CheckProcess.Run(start, [Path.Combine(AppContext.BaseDirectory, PLAYER), PREVIEW,
                bundle, GAME, SLOTS, SECOND_SLOT, output, ..directory]).ExpectExit(OK);
            return File.ReadAllBytes(output);
        }
    }

    [TestMethod]
    public void AMenuBundleWithoutMoviesCanStillSelectANewFile()
    {
        const string GAME = "sc", TITLE = "Opening";
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var window = new PlayWindow(TITLE, WIDTH, HEIGHT);
        using var bundle = new LocalBundleReader(_Pack());
        Assert.IsNull(BundledOpeningMovie.Play(window, bundle, GAME));
    }

    [TestMethod]
    public void KeyboardRoutesAllNineFilesWithoutWritingSaves()
    {
        const string TITLE = "Trilogy", SAVES = "saves", EXISTING = "crystal-2.json", SAVE_CONTENT = "{}";
        const int CRYSTAL = 1, SECOND_FILE = 1;
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var window = new PlayWindow(TITLE, WIDTH, HEIGHT);
        var saves = _directory.CreateSubdirectory(SAVES);
        using var other = new PlayWindow(TITLE, WIDTH, HEIGHT);
        var existing = Path.Combine(saves.FullName, EXISTING);
        File.WriteAllText(existing, SAVE_CONTENT);
        using var bundle = new LocalBundleReader(_Pack());
        Array.ForEach(Enumerable.Range(FIRST, TrilogyMenu.GAMES).ToArray(), game =>
        {
            Array.ForEach(Enumerable.Range(FIRST, TrilogyMenu.FILES).ToArray(), slot =>
            {
                _Press(other, SDL_Scancode.SDL_SCANCODE_ESCAPE);
                _Navigate(window, game, slot);
                _Press(window, SDL_Scancode.SDL_SCANCODE_RETURN);
                if (game != CRYSTAL || slot != SECOND_FILE)
                    _Yes(window);
                var result = BundledTrilogyMenu.Run(window, bundle, saves.FullName);
                Assert.AreEqual(MenuPage.Play, result.Page);
                Assert.AreEqual(game, result.Game);
                Assert.AreEqual(slot, result.Slot);
                Assert.IsTrue(SDL_GetRenderer(window.Handle) == null);
            });
        });
        Assert.AreEqual(EXISTING, saves.GetFiles().Single().Name);
        Assert.AreEqual(SAVE_CONTENT, File.ReadAllText(existing));
    }

    [TestMethod]
    public void DefaultNoPreservesTheSlotAndTwoExplicitYesAnswersArchiveIt()
    {
        const string TITLE = "File selection", SAVES = "saves", CONTENT = "checkpoint bytes";
        const string LYRIC = "lyric", CRYSTAL = "crystal", FIRE_ICE = "fire-ice";
        string[] keys = [LYRIC, CRYSTAL, FIRE_ICE];
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var window = new PlayWindow(TITLE, WIDTH, HEIGHT);
        using var bundle = new LocalBundleReader(_Pack());
        var saves = _directory.CreateSubdirectory(SAVES);
        Array.ForEach(Enumerable.Range(FIRST, TrilogyMenu.GAMES).ToArray(), game =>
        {
            var slot = new SaveSlotFiles(saves.FullName, keys[game], game);
            File.WriteAllText(slot.Path, CONTENT);
            _Navigate(window, game, game);
            _Press(window, SDL_Scancode.SDL_SCANCODE_Y);
            _Yes(window);
            _Press(window, SDL_Scancode.SDL_SCANCODE_RETURN);
            _Press(window, SDL_Scancode.SDL_SCANCODE_RETURN);
            Assert.AreEqual(MenuPage.Play, BundledTrilogyMenu.Run(window, bundle, saves.FullName).Page);
            Assert.AreEqual(CONTENT, File.ReadAllText(slot.Path));
            _Navigate(window, game, game);
            _Press(window, SDL_Scancode.SDL_SCANCODE_Y);
            _Yes(window);
            _Yes(window);
            _Press(window, SDL_Scancode.SDL_SCANCODE_RETURN);
            _Yes(window);
            var next = BundledTrilogyMenu.Run(window, bundle, saves.FullName);
            Assert.AreEqual(MenuPage.Play, next.Page);
            Assert.AreEqual(game, next.Game);
            Assert.AreEqual(game, next.Slot);
            Assert.IsFalse(slot.Occupied);
        });
        var backups = saves.GetFiles();
        Assert.HasCount(TrilogyMenu.GAMES, backups);
        Assert.IsTrue(backups.All(file => File.ReadAllText(file.FullName) == CONTENT));
    }

    private static void _Yes(PlayWindow window)
    {
        _Press(window, SDL_Scancode.SDL_SCANCODE_LEFT);
        _Press(window, SDL_Scancode.SDL_SCANCODE_RETURN);
    }

    private static void _Navigate(PlayWindow window, int game, int slot)
    {
        Array.ForEach(Enumerable.Range(FIRST, game).ToArray(), _ => _Press(window, SDL_Scancode.SDL_SCANCODE_RIGHT));
        _Press(window, SDL_Scancode.SDL_SCANCODE_RETURN);
        _Press(window, SDL_Scancode.SDL_SCANCODE_RETURN);
        _Press(window, SDL_Scancode.SDL_SCANCODE_ESCAPE);
        _Press(window, SDL_Scancode.SDL_SCANCODE_RETURN);
        Array.ForEach(Enumerable.Range(FIRST, slot).ToArray(), _ => _Press(window, SDL_Scancode.SDL_SCANCODE_RIGHT));
    }

    private static void _Press(PlayWindow window, SDL_Scancode key)
    {
        var evt = new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_KEY_DOWN };
        evt.key.scancode = key;
        evt.key.windowID = SDL_GetWindowID(window.Handle);
        Assert.IsTrue(SDL_PushEvent(&evt));
    }

    private string _Pack()
    {
        var fixtures = Path.Combine(AppContext.BaseDirectory, MENU);
        var links = Path.Combine(fixtures, LINKS);
        var texture = SDL_CreateSurface(ATLAS_WIDTH, ATLAS_HEIGHT, SDL_PixelFormat.SDL_PIXELFORMAT_RGBA8888);
        Assert.IsTrue(texture != null);
        try
        {
            Array.ForEach(Directory.GetFiles(links, PATTERN), file =>
            {
                var recipe = JsonNode.Parse(File.ReadAllText(file))!;
                var path = Path.Combine(_directory.FullName, (string)recipe[ID]! + DOT + (string)recipe[FORMAT]!);
                if ((string)recipe[FORMAT]! == PNG)
                    Assert.IsTrue(SDL_SavePNG(texture, path));
                else
                {
                    using var output = File.Create(path);
                    PcmWaveWriter.Write(output, RATE, MONO, new short[FRAMES]);
                }
            });
        }
        finally { SDL_DestroySurface(texture); }
        var bundle = Path.Combine(_directory.FullName, BUNDLE);
        CheckProcess.Dotnet(_directory.FullName, Path.Combine(AppContext.BaseDirectory, TOOL), PACK,
            links, _directory.FullName, bundle, Path.Combine(fixtures, SHARE)).ExpectExit(OK);
        return bundle;
    }
}
