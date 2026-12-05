using System.Text.Json;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class BundledSoundEventChecks
{
    private const string SHARED = "sc.sfx.shared", RING = "sc.sfx.ring.event", THEME = "sc.music.title.event";
    private const string WAV = "wav", JSON = "json", SAMPLE = "sample", EVENT = "sound-event";
    private const string MUSIC = "/Audio/Music.fev", BANK = "/Audio/Global.fsb", TRACK = "A", GAME = "sc";
    private const string LINK = ".asset.json", WAVE = ".wav", DATA = ".json", BUNDLE = "test.boomassets", PACK = "pack-local";
    private const string ONCE = "once", REPEAT = "repeat";
    private const int RATE = 8000, MONO = 1, VERSION = 1, LOOP_START = 1, LOOP_END = 3, FRAMES = 5, NO_FRAMES = 0, ONESHOT_MODE = 1, OK = 0, FAIL = 1;
    private static readonly short[] ORIGINAL = [5, 6, 7, 8, 9], LOOPED = [5, 6, 7, 6, 7];
    private static readonly string APP = Path.Combine(AppContext.BaseDirectory, "Boom.AssetLinks.dll");
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestInitialize]
    public void Prepare()
    {
        const string SECOND = "SecondEvent";
        _Recipe(SHARED, SAMPLE, BANK, WAV, new { selector = TRACK });
        _Recipe(THEME, EVENT, MUSIC, JSON, new { selector = FevMusicChecks.EVENT, waveId = SHARED });
        _Recipe(RING, EVENT, MUSIC, JSON, new { selector = SECOND, waveId = SHARED });
        var project = new FevEventProject(FevMusicChecks.Project(secondMode: ONESHOT_MODE));
        AddEvent(RING, project.Read(SECOND));
        AddEvent(THEME, project.Read(FevMusicChecks.EVENT));
        using var file = File.Create(_Path(SHARED + WAVE));
        PcmWaveWriter.Write(file, RATE, MONO, ORIGINAL, new(LOOP_START, LOOP_END));

        void AddEvent(string id, FevSoundEvent sound) => File.WriteAllBytes(_Path(id + DATA),
            JsonSerializer.SerializeToUtf8Bytes(new { waveId = SHARED, bank = sound.Bank, sample = sound.Sample, mode = sound.Mode == PcmEventMode.Once ? ONCE : REPEAT }));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SameWaveIncludesTheTailForAPickupAndRepeatsForMusic(bool withPreamble)
    {
        if (withPreamble)
        {
            var path = _Path(THEME + DATA);
            File.WriteAllBytes(path, [.. System.Text.Encoding.UTF8.Preamble, .. File.ReadAllBytes(path)]);
        }

        _Pack().ExpectExit(OK);
        using var bundle = new LocalBundleReader(_Path(BUNDLE));
        bundle.Verify();
        Assert.IsTrue(bundle.TryReadSoundEvent(RING, out var ring));
        Assert.IsTrue(bundle.TryReadSoundEvent(THEME, out var theme));
        Assert.AreEqual(ring.Event.WaveId, theme.Event.WaveId);
        var buffer = new short[FRAMES];
        var once = ring.Start();
        Assert.AreEqual(FRAMES, once.Fill(buffer));
        CollectionAssert.AreEqual(ORIGINAL, buffer);
        Assert.AreEqual(NO_FRAMES, once.Fill(buffer));
        Assert.AreEqual(FRAMES, theme.Start().Fill(buffer));
        CollectionAssert.AreEqual(LOOPED, buffer);
    }

    [TestMethod]
    public void MissingWaveRecipePreservesTheExistingBundle()
    {
        _Pack().ExpectExit(OK);
        var previous = File.ReadAllBytes(_Path(BUNDLE));
        File.Delete(_Path(SHARED + LINK));
        var check = _Pack();
        check.ExpectExit(FAIL);
        Assert.Contains(SHARED, check.Error);
        CollectionAssert.AreEqual(previous, File.ReadAllBytes(_Path(BUNDLE)));
    }

    [TestMethod]
    public void ConvertedEventMustReferenceTheWaveInItsRecipe()
    {
        _Pack().ExpectExit(OK);
        var previous = File.ReadAllBytes(_Path(BUNDLE));
        var different = JsonSerializer.SerializeToUtf8Bytes(new { waveId = RING, bank = GAME, sample = TRACK, mode = ONCE });
        File.WriteAllBytes(_Path(THEME + DATA), different);
        var check = _Pack();
        check.ExpectExit(FAIL);
        Assert.Contains(THEME, check.Error);
        CollectionAssert.AreEqual(previous, File.ReadAllBytes(_Path(BUNDLE)));
    }

    private void _Recipe(string id, string kind, string source, string format, object parameters) =>
        File.WriteAllBytes(_Path(id + LINK), JsonSerializer.SerializeToUtf8Bytes(new { version = VERSION, id, game = GAME, kind, source, format, parameters }));
    private string _Path(string name) => Path.Combine(_directory.FullName, name);
    private CheckProcess _Pack() => CheckProcess.Dotnet(_directory.FullName, APP, PACK, _directory.FullName, _directory.FullName, _Path(BUNDLE));
}
