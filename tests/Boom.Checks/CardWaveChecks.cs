using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CardWaveChecks
{
    private const string RECIPE = "sample.asset.json", CARD = "card.cci", OUTPUT = "imported", WAVE = "sc.test.wav";
    private const string COMMAND = "import-cci-wav", SC = "CTR-P-BSYE", FI = "CTR-P-BS6E", SAMPLE = "test.fsb";
    private const string JSON = """{"version":1,"id":"sc.test","game":"sc","kind":"sample","source":"/test.fsb","format":"wav","parameters":{"selector":"A"}}""";
    private const string MUSIC_RECIPE = """{"version":1,"id":"sc.test","game":"sc","kind":"sample","source":"/cuex.fev","format":"wav","parameters":{"selector":"Title"}}""";
    private const string PROJECT = "cuex.fev";
    private const int SUCCESS = 0, FAILURE = 1, RATE = 32000, MONO = 1, START = 1, END = 3;
    private const int IVFC = 1024, LEVEL = 1152, LEVEL_SIZE = 0x44, BLOCK = 0x4c, EXPONENT = 7;
    private const int HEADER = 40, DIRECTORIES_FIELD = 12, FILES_FIELD = 28, DATA_FIELD = 36;
    private const int DIRECTORY_BYTES = 24, FILE_BYTES = 48, SIBLING = 4, CHILD_DIR = 8, FIRST_FILE = 12;
    private const int SAMPLE_SIZE = 16, NAME_BYTES = 28, NAME = 32, NONE = -1, ROOT = 0, WORD = sizeof(int);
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
        CheckProcess.Dotnet(_directory.FullName, APP, COMMAND, CARD, RECIPE, OUTPUT).ExpectExit(SUCCESS);
        var wav = PcmWaveReader.Read(File.ReadAllBytes(Path.Combine(_directory.FullName, OUTPUT, WAVE)));
        CollectionAssert.AreEqual(EXPECTED, wav.Samples);
        Assert.AreEqual(new SampleLoop(START, END), wav.Loop);
    }

    private static byte[] _Image(string product, byte[]? project = null)
    {
        const uint EXTRA_SPACE = 2;
        var card = CardRomFsChecks.Image(product, EXTRA_SPACE);
        var bank = Fsb5BankChecks.Fixture();
        const int FILES = HEADER + DIRECTORY_BYTES, FILE_DATA_OFFSET = 8;
        var fileBytes = project == null ? FILE_BYTES : FILE_BYTES + FILE_BYTES;
        var data = FILES + fileBytes;
        Put(IVFC + LEVEL_SIZE, data + bank.Length + (project?.Length ?? ROOT));
        Put(IVFC + BLOCK, EXPONENT);
        Put(LEVEL, HEADER);
        Put(LEVEL + DIRECTORIES_FIELD, HEADER);
        Put(LEVEL + DIRECTORIES_FIELD + WORD, DIRECTORY_BYTES);
        Put(LEVEL + FILES_FIELD, FILES);
        Put(LEVEL + FILES_FIELD + WORD, fileBytes);
        Put(LEVEL + DATA_FIELD, data);
        Put(LEVEL + HEADER + CHILD_DIR, NONE);
        Put(LEVEL + HEADER + FIRST_FILE, ROOT);
        Put(LEVEL + FILES + SIBLING, project == null ? NONE : FILE_BYTES);
        Put(LEVEL + FILES + SAMPLE_SIZE, bank.Length);
        Put(LEVEL + FILES + NAME_BYTES, Encoding.Unicode.GetBytes(SAMPLE, card.AsSpan(LEVEL + FILES + NAME)));
        bank.CopyTo(card, LEVEL + data);
        if (project != null)
        {
            var entry = LEVEL + FILES + FILE_BYTES;
            Put(entry + SIBLING, NONE);
            Put(entry + FILE_DATA_OFFSET, bank.Length);
            Put(entry + SAMPLE_SIZE, project.Length);
            Put(entry + NAME_BYTES, Encoding.Unicode.GetBytes(PROJECT, card.AsSpan(entry + NAME)));
            project.CopyTo(card, LEVEL + data + bank.Length);
        }
        return card;

        void Put(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(card.AsSpan(at), value);
    }
}
