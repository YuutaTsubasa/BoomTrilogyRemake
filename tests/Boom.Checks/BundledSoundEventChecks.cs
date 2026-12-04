using System.Buffers.Binary;
using System.Text.Json;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class BundledSoundEventChecks
{
    private const string SHARED = "sc.sfx.shared", RING = "sc.sfx.ring.event", THEME = "sc.music.title.event";
    private const string WAV = "wav", JSON = "json", SAMPLE = "sample", EVENT = "sound-event";
    private const string MUSIC = "/Audio/Music.fev", BANK = "/Audio/test.fsb", TRACK = "A", GAME = "sc";
    private const string LINK = ".asset.json", DATA = ".json", BUNDLE = "test.assets.zip", PACK = "pack-local", ONCE = "once";
    private const int VERSION = 1, LOOP_LAST_FRAME = 1, FRAMES = 3, NO_FRAMES = 0, ONESHOT_MODE = 1, OK = 0, FAIL = 1;
    private static readonly short[] ORIGINAL = [1, 2, 3], LOOPED = [1, 2, 2];
    private static readonly string APP = Path.Combine(AppContext.BaseDirectory, "Boom.AssetLinks.dll");
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestInitialize]
    public void Prepare()
    {
        const string SECOND = "SecondEvent", CARD = "fixture.cci", PRODUCT = "CTR-P-BSYE", AUDIO = "Audio", IMPORT = "import-cci";
        _Recipe(SHARED, SAMPLE, BANK, WAV, new { selector = TRACK });
        _Recipe(THEME, EVENT, MUSIC, JSON, new { selector = FevMusicChecks.EVENT, waveId = SHARED });
        _Recipe(RING, EVENT, MUSIC, JSON, new { selector = SECOND, waveId = SHARED });
        var bank = Fsb5BankChecks.Fixture();
        BinaryPrimitives.WriteInt32LittleEndian(bank.AsSpan((int)Fsb5BankChecks.ByteField.LoopLast), LOOP_LAST_FRAME);
        var project = FevMusicChecks.Project(secondMode: ONESHOT_MODE);
        File.WriteAllBytes(_Path(CARD), CardFilesFixture.Image(PRODUCT, AUDIO, (Path.GetFileName(BANK), bank), (Path.GetFileName(MUSIC), project)));
        Array.ForEach(new[] { SHARED, RING, THEME }, id =>
            CheckProcess.Dotnet(_directory.FullName, APP, IMPORT, CARD, id + LINK, _directory.FullName).ExpectExit(OK));
        File.Delete(_Path(CARD));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void SameWaveIncludesTheTailForAPickupAndRepeatsForMusic(bool withPreamble)
    {
        var themePath = _Path(THEME + DATA);
        var bytes = File.ReadAllBytes(themePath);
        if (withPreamble)
        {
            bytes = [.. System.Text.Encoding.UTF8.Preamble, .. bytes];
            File.WriteAllBytes(themePath, bytes);
        }
        _Pack().ExpectExit(OK);
        using var bundle = new LocalBundleReader(_Path(BUNDLE));
        bundle.Verify();
        CollectionAssert.AreEqual(bytes, bundle.Read(THEME));
        Assert.IsTrue(bundle.TryReadSoundEvent(RING, out var ring));
        Assert.IsTrue(bundle.TryReadSoundEvent(THEME, out var theme));
        Assert.AreEqual(new PcmEvent(SHARED, FevMusicChecks.BANK, TRACK, PcmEventMode.Once), ring.Event);
        Assert.AreEqual(new PcmEvent(SHARED, FevMusicChecks.BANK, TRACK, PcmEventMode.Repeat), theme.Event);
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
