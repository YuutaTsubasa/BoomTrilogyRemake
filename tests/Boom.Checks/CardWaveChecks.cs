using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CardWaveChecks
{
    private const string RECIPE = "sample.asset.json", CARD = "card.cci", OUTPUT = "imported", WAVE = "sc.test.wav";
    private const string COMMAND = "import-cci-wav", IMPORT = "import-cci", SC = "CTR-P-BSYE", FI = "CTR-P-BS6E", SAMPLE = "test.fsb";
    private const string JSON = """{"version":1,"id":"sc.test","game":"sc","kind":"sample","source":"/test.fsb","format":"wav","parameters":{"selector":"A"}}""";
    private const string MUSIC_RECIPE = """{"version":1,"id":"sc.test","game":"sc","kind":"sample","source":"/cuex.fev","format":"wav","parameters":{"selector":"Title"}}""";
    private const string PROJECT = "cuex.fev";
    private const int SUCCESS = 0, FAILURE = 1, RATE = 32000, MONO = 1, START = 1, END = 3;
    private static readonly short[] EXPECTED = [1, 2, 3];
    private static readonly string APP = Path.Combine(AppContext.BaseDirectory, "Boom.AssetLinks.dll");
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void ImportsTheSelectedSampleAndPreservesTheWavOnFailure()
    {
        var recipe = Path.Combine(_directory.FullName, RECIPE);
        File.WriteAllText(recipe, JSON);
        var card = Path.Combine(_directory.FullName, CARD);
        File.WriteAllBytes(card, _Image(SC));
        Run().ExpectExit(SUCCESS);
        var path = Path.Combine(_directory.FullName, OUTPUT, WAVE);
        var bytes = File.ReadAllBytes(path);
        var wave = PcmWaveReader.Read(bytes);
        Assert.AreEqual(RATE, wave.SampleRate);
        Assert.AreEqual(MONO, wave.Channels);
        Assert.AreEqual(new SampleLoop(START, END), wave.Loop);
        CollectionAssert.AreEqual(EXPECTED, wave.Samples);
        File.WriteAllBytes(card, _Image(FI));
        var wrong = Run();
        wrong.ExpectExit(FAILURE);
        StringAssert.StartsWith(wrong.Error, CARD);
        Assert.Contains(FI, wrong.Error);
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(path));

        File.WriteAllText(recipe, string.Empty);
        var invalid = Run();
        invalid.ExpectExit(FAILURE);
        StringAssert.StartsWith(invalid.Error, RECIPE);

        CheckProcess Run() => CheckProcess.Dotnet(_directory.FullName, APP, COMMAND, CARD, RECIPE, OUTPUT);
    }

    [TestMethod]
    public void ReadsTheEventAndOpensItsDeclaredSiblingBank()
    {
        File.WriteAllText(Path.Combine(_directory.FullName, RECIPE), MUSIC_RECIPE);
        File.WriteAllBytes(Path.Combine(_directory.FullName, CARD), _Image(SC, FevMusicChecks.Project()));
        CheckProcess.Dotnet(_directory.FullName, APP, IMPORT, CARD, RECIPE, OUTPUT).ExpectExit(SUCCESS);
        var wav = PcmWaveReader.Read(File.ReadAllBytes(Path.Combine(_directory.FullName, OUTPUT, WAVE)));
        CollectionAssert.AreEqual(EXPECTED, wav.Samples);
        Assert.AreEqual(new SampleLoop(START, END), wav.Loop);
    }

    private static byte[] _Image(string product, byte[]? project = null) => project == null
        ? CardFilesFixture.Image(product, (SAMPLE, Fsb5BankChecks.Fixture()))
        : CardFilesFixture.Image(product, (SAMPLE, Fsb5BankChecks.Fixture()), (PROJECT, project));
}
