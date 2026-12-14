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
    private const string MP4 = "mp4", FIXTURES = "Fixtures", PATTERN_MOVIE = "test-pattern.mp4";
    private const string MOVIE_ID = "sc.movie.intro", CUE_ID = "sc.movie.intro.captions.en";
    private static readonly string[] TWO_TRACKS = [
        "-nostdin", "-v", "error", "-f", "lavfi", "-i", "color=c=blue:s=64x64:r=10:d=0.5",
        "-f", "lavfi", "-i", "anullsrc=r=24000:cl=mono:d=0.5", "-f", "lavfi", "-i", "sine=frequency=660:sample_rate=24000:duration=0.5",
        "-map", "0:v", "-map", "1:a", "-map", "2:a", "-c:v", "mpeg4", "-c:a", "aac", "-threads", "1"];
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void SilentOpeningPresentsItsFramesAndCaption()
    {
        const string GAME = "sc", TITLE = "Opening", MISSING = "missing.captions";
        const int VIDEO_FRAMES = 120, CUES = 1;
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var window = new PlayWindow(TITLE, WIDTH, HEIGHT);
        using var bundle = _PackMovie(Path.Combine(AppContext.BaseDirectory, FIXTURES, PATTERN_MOVIE));
        Assert.ThrowsExactly<InvalidDataException>(() => BundledOpeningMovie.PlayMovie(window, bundle, MOVIE_ID, FIRST));
        Assert.ThrowsExactly<FileNotFoundException>(() => BundledOpeningMovie.PlayMovie(window, bundle, MOVIE_ID, captionsId: MISSING));
        var played = BundledOpeningMovie.Play(window, bundle, GAME);
        Assert.IsNotNull(played);
        var playback = played.Value;
        Assert.AreEqual(PlaybackEnd.Completed, playback.End);
        Assert.AreEqual(VIDEO_FRAMES, playback.Frames);
        Assert.AreEqual(CUES, playback.Captions);
        Assert.AreEqual((long)FIRST, playback.AudioFrames);
    }

    [TestMethod]
    public void CinemaSelectsTheSecondAudioTrackAndReturnsTheWindow()
    {
        const string TITLE = "Cinema", FFMPEG = "ffmpeg", CLIP = "two-tracks.mp4";
        const string NEEDS_FFMPEG = "This fixture requires FFmpeg on the desktop playback backend.";
        const int SECOND = 1, MISSING = 2, VIDEO_FRAMES = 5, CUES = 1;
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux())
            Assert.Inconclusive(NEEDS_FFMPEG);

        CheckProcess.Run(new ProcessStartInfo(FFMPEG) { WorkingDirectory = _directory.FullName }, [..TWO_TRACKS, CLIP]).ExpectExit(OK);
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var window = new PlayWindow(TITLE, WIDTH, HEIGHT);
        using var bundle = _PackMovie(Path.Combine(_directory.FullName, CLIP));
        using var movie = OpeningMovieFile.TryOpen(bundle, MOVIE_ID);
        Assert.IsNotNull(movie);
        var silent = movie.Audio(null);
        var tone = movie.Audio(SECOND);
        Assert.IsNotNull(silent);
        Assert.IsNotNull(tone);
        Assert.IsTrue(silent.Value.Samples.All(sample => sample == FIRST));
        Assert.IsTrue(tone.Value.Samples.Any(sample => sample != FIRST));
        Assert.ThrowsExactly<InvalidDataException>(() => movie.Audio(MISSING));
        var played = BundledOpeningMovie.PlayMovie(window, bundle, MOVIE_ID, SECOND, CUE_ID);
        Assert.IsNotNull(played);
        Assert.AreEqual(PlaybackEnd.Completed, played.Value.End);
        Assert.AreEqual(VIDEO_FRAMES, played.Value.Frames);
        Assert.AreEqual(CUES, played.Value.Captions);
        Assert.IsGreaterThan((long)FIRST, played.Value.AudioFrames);
        Assert.IsTrue(SDL_GetRenderer(window.Handle) == null);
        _Press(window, SDL_Scancode.SDL_SCANCODE_ESCAPE);
        Assert.AreEqual(PlaybackEnd.Skipped, BundledOpeningMovie.PlayMovie(window, bundle, MOVIE_ID)?.End);
        Assert.IsTrue(SDL_GetRenderer(window.Handle) == null);
    }

    [TestMethod]
    public void CinemaAcceptsUnnamedCuesOnlyForWiiMovieCaptions()
    {
        const string MOVIE = "rol.movie.example", CAPTIONS = MOVIE + ".captions.en", LINK = ".asset.json";
        const string OPENING = "opening", VIDEO = MOVIE + ".mp4", JSON = ".json", TITLE = "Cinema";
        const string MOVIE_LINK = """
            {"version":1,"id":"rol.movie.example","game":"rol","kind":"movie","source":"/content/Sonic_Crytek/Movies/example.bk2","format":"mp4","parameters":{}}
            """;
        const string CAPTION_LINK = """
            {"version":1,"id":"rol.movie.example.captions.en","game":"rol","kind":"movie-captions","source":"/content/Sonic_Crytek/Movies/example.bk2","format":"json","parameters":{"selector":"English"}}
            """;
        const string CUE = """[{"startMilliseconds":0,"endMilliseconds":500,"speaker":"","text":"First line"}]""";
        const int CUES = 1;
        var links = _directory.CreateSubdirectory(LINKS).FullName;
        File.WriteAllText(Path.Combine(links, MOVIE + LINK), MOVIE_LINK);
        File.WriteAllText(Path.Combine(links, CAPTIONS + LINK), CAPTION_LINK);
        File.Copy(Path.Combine(AppContext.BaseDirectory, OPENING, CUE_ID + LINK), Path.Combine(links, CUE_ID + LINK));
        File.Copy(Path.Combine(AppContext.BaseDirectory, FIXTURES, PATTERN_MOVIE), Path.Combine(_directory.FullName, VIDEO));
        File.WriteAllText(Path.Combine(_directory.FullName, CAPTIONS + JSON), CUE);
        File.WriteAllText(Path.Combine(_directory.FullName, CUE_ID + JSON), CUE);
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var window = new PlayWindow(TITLE, WIDTH, HEIGHT);
        using var bundle = new LocalBundleReader(_Pack());
        bundle.Verify();
        Assert.ThrowsExactly<InvalidDataException>(() => BundledOpeningMovie.PlayMovie(window, bundle, MOVIE, captionsId: CUE_ID));
        var played = BundledOpeningMovie.PlayMovie(window, bundle, MOVIE, captionsId: CAPTIONS);
        Assert.IsNotNull(played);
        Assert.AreEqual(PlaybackEnd.Completed, played.Value.End);
        Assert.AreEqual(CUES, played.Value.Captions);
    }

    private LocalBundleReader _PackMovie(string path)
    {
        const string OPENING = "opening", VIDEO = MOVIE_ID + ".mp4", SUBTITLES = CUE_ID + ".json";
        const string CUE = """[{"startMilliseconds":0,"endMilliseconds":500,"speaker":"Narrator","text":"First line"}]""";
        var links = _directory.CreateSubdirectory(LINKS);
        Array.ForEach(Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, OPENING), PATTERN),
            file => File.Copy(file, Path.Combine(links.FullName, Path.GetFileName(file))));
        File.Copy(path, Path.Combine(_directory.FullName, VIDEO));
        File.WriteAllText(Path.Combine(_directory.FullName, SUBTITLES), CUE);
        return new LocalBundleReader(_Pack());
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

    [TestMethod]
    public void MissingAudioDeviceAllowsChoosingAFile()
    {
        const string UNAVAILABLE = "unavailable-test-driver", TITLE = "Trilogy";
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var window = new PlayWindow(TITLE, WIDTH, HEIGHT);
        using var bundle = new LocalBundleReader(_Pack());
        var previous = SDL_GetHint(SDL_HINT_AUDIO_DRIVER);
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, UNAVAILABLE, SDL_HintPriority.SDL_HINT_OVERRIDE));
        try
        {
            _Navigate(window, FIRST, FIRST);
            _Press(window, SDL_Scancode.SDL_SCANCODE_RETURN);
            _Yes(window);
            var result = BundledTrilogyMenu.Run(window, bundle, _directory.FullName);
            Assert.AreEqual(MenuPage.Play, result.Page);
            Assert.AreEqual(FIRST, result.Slot);
        }
        finally
        {
            if (previous == null)
                SDL_ResetHint(SDL_HINT_AUDIO_DRIVER);
            else
                SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, previous, SDL_HintPriority.SDL_HINT_OVERRIDE);
        }
    }

    private static void _Press(PlayWindow window, SDL_Scancode key)
    {
        var evt = new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_KEY_DOWN };
        evt.key.scancode = key;
        evt.key.windowID = SDL_GetWindowID(window.Handle);
        Assert.IsTrue(SDL_PushEvent(&evt));
    }

    [TestMethod]
    [DataRow(0, MenuPage.Library)]
    [DataRow(1, MenuPage.Slots)]
    [DataRow(2, MenuPage.Slots)]
    public void BundledMovieAdvancesAndLoopsAtItsOwnDuration(int game, MenuPage page)
    {
        const string DECODER_REQUIRED = "No title movie decoder on this platform.";
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsLinux())
            Assert.Inconclusive(DECODER_REQUIRED);

        const string TITLE = "Trilogy", START = "start.png", MOVED = "moved.png", LOOP = "loop.png";
        const int NEXT_FRAME_MS = 17, MID_MS = 1250, LOOP_MS = 2000;
        Assert.IsTrue(SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, DUMMY, SDL_HintPriority.SDL_HINT_OVERRIDE));
        using var window = new PlayWindow(TITLE, WIDTH, HEIGHT);
        using var bundle = new LocalBundleReader(_Pack(motion: true));
        var menu = new TrilogyMenu(game, new int[TrilogyMenu.GAMES], page);
        byte[] Preview(string file, int ms)
        {
            var path = Path.Combine(_directory.FullName, file);
            BundledTrilogyMenu.Preview(window, bundle, _directory.FullName, menu, path, TimeSpan.FromMilliseconds(ms));
            return File.ReadAllBytes(path);
        }

        var first = Preview(START, FIRST);
        Assert.IsFalse(first.SequenceEqual(Preview(MOVED, NEXT_FRAME_MS)));
        Assert.IsFalse(first.SequenceEqual(Preview(MOVED, MID_MS)));
        CollectionAssert.AreEqual(first, Preview(LOOP, LOOP_MS));
    }

    private string _Pack(bool motion = false)
    {
        var fixtures = Path.Combine(AppContext.BaseDirectory, MENU);
        var links = _directory.CreateSubdirectory(LINKS).FullName;
        var texture = SDL_CreateSurface(ATLAS_WIDTH, ATLAS_HEIGHT, SDL_PixelFormat.SDL_PIXELFORMAT_RGBA8888);
        Assert.IsTrue(texture != null);
        try
        {
            Array.ForEach(Directory.GetFiles(Path.Combine(fixtures, LINKS), PATTERN), file =>
            {
                var recipe = JsonNode.Parse(File.ReadAllText(file))!;
                var format = (string)recipe[FORMAT]!;
                if (format == MP4 && !motion)
                    return;

                File.Copy(file, Path.Combine(links, Path.GetFileName(file)));
                var path = Path.Combine(_directory.FullName, (string)recipe[ID]! + DOT + format);
                if (format == MP4)
                    File.Copy(Path.Combine(AppContext.BaseDirectory, FIXTURES, PATTERN_MOVIE), path);
                else if (format == PNG)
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
