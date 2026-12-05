using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LocalBundleStoreChecks
{
    private sealed class FailingStream(byte[] prefix) : MemoryStream(prefix)
    {
        private bool _failed;

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = base.Read(buffer, offset, count);
            if (read != NO_BYTES)
                return read;

            if (!_failed)
            {
                _failed = true;
                throw new IOException("Simulated stream read failure.");
            }

            return NO_BYTES;
        }

        public override int Read(Span<byte> buffer)
        {
            var read = base.Read(buffer);
            if (read != NO_BYTES)
                return read;

            if (!_failed)
            {
                _failed = true;
                throw new IOException("Simulated stream read failure.");
            }

            return NO_BYTES;
        }
    }

    private const string RECIPES = "recipes", RECIPE = "sc.campaign.map.asset.json", ID = "sc.campaign.map";
    private const string FORMAT = "json", LOCAL = "local", INDEX = "catalog.json", DATA = "data/", DOT = ".";
    private const string FIRST_CONTENT = "{\"version\":1}", SECOND_CONTENT = "{\"version\":2}", NOT_A_ZIP = "not a zip";
    private const string SUBDIR = "store", TMP_PATTERN = "*.tmp", BLANK = "   ";
    private const int VERSION = 1, LAST_BYTE = 1, SINGLE = 1, NO_BYTES = 0, HALF = 2;
    private const byte FLIP = 0xFF;
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void VerifiedStreamImportsAtomicallyAndReplacesExistingBundle()
    {
        var destination = Path.Combine(_directory.FullName, SUBDIR, LocalBundleReader.DEFAULT_FILE);
        using (var first = new MemoryStream(_BuildBundle(FIRST_CONTENT, tamper: false)))
            LocalBundleStore.Import(first, destination);

        using (var reader = new LocalBundleReader(destination))
            Assert.AreEqual(FIRST_CONTENT, Encoding.UTF8.GetString(reader.Read(ID)));

        using (var second = new MemoryStream(_BuildBundle(SECOND_CONTENT, tamper: false)))
            LocalBundleStore.Import(second, destination);

        using (var updated = new LocalBundleReader(destination))
            Assert.AreEqual(SECOND_CONTENT, Encoding.UTF8.GetString(updated.Read(ID)));

        var storeFiles = Directory.GetFiles(Path.Combine(_directory.FullName, SUBDIR));
        Assert.HasCount(SINGLE, storeFiles);
        Assert.IsEmpty(Directory.GetFiles(Path.Combine(_directory.FullName, SUBDIR), TMP_PATTERN));
    }

    [TestMethod]
    public void CorruptOrNonArchiveStreamPreservesExistingBundleAndDeletesStaging()
    {
        var destination = Path.Combine(_directory.FullName, SUBDIR, LocalBundleReader.DEFAULT_FILE);
        using (var first = new MemoryStream(_BuildBundle(FIRST_CONTENT, tamper: false)))
            LocalBundleStore.Import(first, destination);
        var original = File.ReadAllBytes(destination);

        using (var tampered = new MemoryStream(_BuildBundle(SECOND_CONTENT, tamper: true)))
            Assert.ThrowsExactly<InvalidDataException>(() => LocalBundleStore.Import(tampered, destination));
        CollectionAssert.AreEqual(original, File.ReadAllBytes(destination));
        Assert.IsEmpty(Directory.GetFiles(Path.Combine(_directory.FullName, SUBDIR), TMP_PATTERN));

        using (var garbage = new MemoryStream(Encoding.UTF8.GetBytes(NOT_A_ZIP)))
            Assert.ThrowsExactly<InvalidDataException>(() => LocalBundleStore.Import(garbage, destination));
        CollectionAssert.AreEqual(original, File.ReadAllBytes(destination));
        Assert.IsEmpty(Directory.GetFiles(Path.Combine(_directory.FullName, SUBDIR), TMP_PATTERN));
    }

    [TestMethod]
    public void MidStreamIoFailurePreservesExistingBundleAndDeletesStaging()
    {
        var destination = Path.Combine(_directory.FullName, SUBDIR, LocalBundleReader.DEFAULT_FILE);
        using (var first = new MemoryStream(_BuildBundle(FIRST_CONTENT, tamper: false)))
            LocalBundleStore.Import(first, destination);
        var original = File.ReadAllBytes(destination);

        var partial = _BuildBundle(SECOND_CONTENT, tamper: false);
        using var failing = new FailingStream(partial[..(partial.Length / HALF)]);
        Assert.ThrowsExactly<IOException>(() => LocalBundleStore.Import(failing, destination));
        CollectionAssert.AreEqual(original, File.ReadAllBytes(destination));
        Assert.IsEmpty(Directory.GetFiles(Path.Combine(_directory.FullName, SUBDIR), TMP_PATTERN));
    }

    [TestMethod]
    public void InvalidArgumentsAreRejected()
    {
        var destination = Path.Combine(_directory.FullName, LocalBundleReader.DEFAULT_FILE);
        Assert.ThrowsExactly<ArgumentNullException>(() => LocalBundleStore.Import(null!, destination));
        using var stream = new MemoryStream();
        Assert.ThrowsExactly<ArgumentException>(() => LocalBundleStore.Import(stream, BLANK));
    }

    private static byte[] _BuildBundle(string jsonText, bool tamper)
    {
        var recipe = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, RECIPES, RECIPE)));
        var content = Encoding.UTF8.GetBytes(jsonText);
        var expectedHash = Convert.ToHexString(SHA256.HashData(content));
        if (tamper)
            content[^LAST_BYTE] = (byte)(content[^LAST_BYTE] == FLIP ? byte.MinValue : FLIP);
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var entry = zip.CreateEntry(DATA + ID + DOT + FORMAT).Open())
                entry.Write(content);
            using (var index = zip.CreateEntry(INDEX).Open())
            JsonSerializer.Serialize(index, new
            {
                version = VERSION,
                mode = LOCAL,
                recipes = new[] { recipe },
                items = new[] { new { id = ID, format = FORMAT, length = content.Length, sha256 = expectedHash } }
            });
        }

        return buffer.ToArray();
    }
}
