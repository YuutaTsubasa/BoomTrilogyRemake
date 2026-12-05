using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class ConvertedGlbChecks
{
    private const string ID = "rol.scene.lyrics-tomb", MODEL = ID + ".glb", ENTRY = "data/" + MODEL;
    private const string INDEX = "catalog.json", ITEMS = "items", SHA = "sha256";
    private const int OK = 0, FAILURE = 1, BINARY_BYTES = 4 * 1024 * 1024;
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void CleanUp() => _directory.Delete(recursive: true);

    [TestMethod]
    public void OfflineModelChecksTheEmbeddedBufferWhileStreamingItsPayload()
    {
        const string APP = "Boom.AssetLinks.dll", RECIPES = "recipes", RECIPE = ID + ".asset.json", PACK = "pack-local";
        var dir = _directory.FullName;
        File.Copy(Path.Combine(AppContext.BaseDirectory, RECIPES, RECIPE), Path.Combine(dir, RECIPE));
        var output = Path.Combine(dir, LocalBundleReader.DEFAULT_FILE);
        var model = Path.Combine(dir, MODEL);
        CheckProcess Pack() => CheckProcess.Dotnet(dir, Path.Combine(AppContext.BaseDirectory, APP), PACK, dir, dir, output);
        const int BUFFER_START = 0, OUT_OF_BOUNDS_OFFSET = 1;
        var valid = _Model(BUFFER_START);
        File.WriteAllBytes(model, valid);
        Pack().ExpectExit(OK);
        using (var reader = new LocalBundleReader(output))
        {
            var start = GC.GetAllocatedBytesForCurrentThread();
            reader.Verify();
            Assert.IsTrue(GC.GetAllocatedBytesForCurrentThread() - start < BINARY_BYTES);
            CollectionAssert.AreEqual(valid, reader.Read(ID));
        }

        var previous = File.ReadAllBytes(output);
        var invalid = _Model(OUT_OF_BOUNDS_OFFSET);
        File.WriteAllBytes(model, invalid);
        var failed = Pack();
        failed.ExpectExit(FAILURE);
        Assert.Contains(ID, failed.Error);
        CollectionAssert.AreEqual(previous, File.ReadAllBytes(output));

        using (var zip = ZipFile.Open(output, ZipArchiveMode.Update))
        {
            var index = zip.GetEntry(INDEX)!;
            JsonNode catalog;
            using (var stream = index.Open())
                catalog = JsonNode.Parse(stream)!;
            catalog[ITEMS]!.AsArray().Single()![SHA] = Convert.ToHexString(SHA256.HashData(invalid));
            index.Delete();
            using (var stream = zip.CreateEntry(INDEX).Open())
                JsonSerializer.Serialize(stream, catalog);
            zip.GetEntry(ENTRY)!.Delete();
            using var entry = zip.CreateEntry(ENTRY).Open();
            entry.Write(invalid);
        }

        using var corrupt = new LocalBundleReader(output);
        Assert.Contains(ID, Assert.ThrowsExactly<InvalidDataException>(corrupt.Verify).Message);
        Assert.Contains(ID, Assert.ThrowsExactly<InvalidDataException>(() => corrupt.Read(ID)).Message);
    }

    private static byte[] _Model(int offset)
    {
        const int WORD = sizeof(int), HEADERS = 28, MAGIC = 0x46546C67, VERSION = 2, JSON = 0x4E4F534A, BIN = 0x004E4942;
        const string GLTF_VERSION = "2.0";
        const int EMBEDDED_BUFFER = 0, MAX_PADDING = WORD - 1;
        var json = JsonSerializer.Serialize(new { asset = new { version = GLTF_VERSION }, buffers = new[] { new { byteLength = BINARY_BYTES } },
            bufferViews = new[] { new { buffer = EMBEDDED_BUFFER, byteOffset = offset, byteLength = BINARY_BYTES } }, accessors = Array.Empty<int>() });
        var aligned = json.PadRight((json.Length + MAX_PADDING) / WORD * WORD);
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write(MAGIC);
        writer.Write(VERSION);
        writer.Write(HEADERS + aligned.Length + BINARY_BYTES);
        writer.Write(aligned.Length);
        writer.Write(JSON);
        writer.Write(Encoding.UTF8.GetBytes(aligned));
        writer.Write(BINARY_BYTES);
        writer.Write(BIN);
        writer.Write(new byte[BINARY_BYTES]);
        return output.ToArray();
    }
}
