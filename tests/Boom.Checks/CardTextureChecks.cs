using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Images;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class CardTextureChecks
{
    private const string CCI = "import-cci", WAVE_ONLY = "import-cci-wav", CARD = "card.cci", SC = "CTR-P-BSYE";
    private const string SOURCE = "level.asan.cooked", RECIPE = "texture.asset.json", RESULT = "sc.test.png", OUTPUT = "imported";
    private const string JSON = """{"version":1,"id":"sc.test","game":"sc","kind":"texture","source":"/level.asan.cooked","format":"png","parameters":{"selector":"Icon.tga"}}""";
    private const string ASAN = "ASAN", ASDB = "ASDB", TEXR = "TEXR", TXRH = "TXRH", T3DS = "T3DS", CTPK = "CTPK", SELECTOR = "Icon.tga", OTHER = "Other.tga";
    private const string FORM = "FORM", PROFILE = "PROF";
    private const int ONE = 1, WORD = 4, CHUNK_HEADER = 8, NAME_OFFSET = 12, METADATA = 44;
    private const int VERSION = 4, COUNT = 6, DATA = 8, LENGTH = 12, ENTRY_LENGTH = 36, WIDTH = 48, HEIGHT = 50, MIPS = 52;
    private const int TEXTURE_HEADER = 64, EDGE = 8, AREA = EDGE * EDGE * WORD, SUCCESS = 0, FAILURE = 1;
    private static readonly byte[] PIXEL = [20, 110, 255, 15], EXPECTED = [15, 255, 110, 20];
    private static readonly string APP = Path.Combine(AppContext.BaseDirectory, "Boom.AssetLinks.dll");
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ImportsOnlyTheRequestedTextureAndPreservesPriorPngOnError(bool standalone)
    {
        var path = Path.Combine(_directory.FullName, CARD);
        File.WriteAllText(Path.Combine(_directory.FullName, RECIPE), JSON);
        var image = TextureFixture();
        byte[] other = [.. _Tag(TXRH, _Info(OTHER)), .. _Tag(T3DS, [])];
        byte[] selected = [.. _Tag(T3DS, image), .. _Tag(TXRH, _Info(SELECTOR))];
        Card([.. _Tag(TEXR, other), .. _Tag(TEXR, selected)]);
        Run(WAVE_ONLY).ExpectExit(FAILURE);
        Run(CCI).ExpectExit(SUCCESS);
        var destination = Path.Combine(_directory.FullName, OUTPUT, RESULT);
        var png = File.ReadAllBytes(destination);
        var rgba = PngImage.Decode(png);
        Assert.AreEqual(EDGE, rgba.Width);
        Assert.AreEqual(EDGE, rgba.Height);
        CollectionAssert.AreEqual(EXPECTED, rgba.Rgba[..WORD]);
        Card([.. _Tag(TEXR, selected), .. _Tag(TEXR, selected)]);
        var duplicate = Run(CCI);
        duplicate.ExpectExit(FAILURE);
        Assert.Contains(SELECTOR, duplicate.Error);
        Card([.. _Tag(TEXR, other), ONE]);
        Run(CCI).ExpectExit(FAILURE);
        CollectionAssert.AreEqual(png, File.ReadAllBytes(destination));

        void Card(byte[] data) => File.WriteAllBytes(path, CardFilesFixture.Image(SC, (SOURCE,
            standalone ? _Tag(FORM, _Tag(PROFILE, data)) : _Tag(ASAN, _Tag(ASDB, data)))));
        CheckProcess Run(string command) => CheckProcess.Dotnet(_directory.FullName, APP, command, CARD, RECIPE, OUTPUT);
    }

    private static byte[] _Tag(string tag, byte[] data)
    {
        var bytes = new byte[CHUNK_HEADER + data.Length];
        Encoding.ASCII.GetBytes(tag, bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(WORD), WORD + data.Length);
        data.CopyTo(bytes, CHUNK_HEADER);
        return bytes;
    }

    private static byte[] _Info(string selector)
    {
        var bytes = new byte[METADATA];
        Encoding.ASCII.GetBytes(selector, bytes.AsSpan(NAME_OFFSET));
        return bytes;
    }

    internal static byte[] TextureFixture()
    {
        var bytes = new byte[TEXTURE_HEADER + AREA];
        Encoding.ASCII.GetBytes(CTPK, bytes);
        bytes[VERSION] = ONE;
        bytes[COUNT] = ONE;
        bytes[WIDTH] = EDGE;
        bytes[HEIGHT] = EDGE;
        bytes[MIPS] = ONE;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(DATA), TEXTURE_HEADER);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(LENGTH), AREA);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(ENTRY_LENGTH), AREA);
        PIXEL.CopyTo(bytes, TEXTURE_HEADER);
        return bytes;
    }
}
