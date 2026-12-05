using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

public sealed partial class LyricGeometryChecks
{
    [TestMethod]
    [DataRow(0, BUFFER_BYTES)]
    [DataRow(128 * 1024, BUFFER_BYTES)]
    [DataRow(0, 4 * 1024 * 1024)]
    public void OfflinePackingAndVerificationRejectAnOutOfBoundsViewWithAMatchingDigest(int minimumJsonLength, int binaryLength)
    {
        const string ID = "rol.scene.lyrics-tomb", EXT = ".glb", INDEX = "catalog.json";
        const string RECIPE = ID + ".asset.json", ORIGINAL = "\"byteOffset\":96", OFFSET = "\"byteOffset\":";
        const string PACK = "pack-local", ARCHIVE = "test.assets.zip", RECIPES = "recipes", APP = "Boom.AssetLinks.dll";
        const string DATA = "data/", ITEMS = "items", SHA = "sha256", LENGTH = "length";
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var output = Path.Combine(directory.FullName, ARCHIVE);
            var source = Path.Combine(directory.FullName, ID + EXT);
            File.Copy(Path.Combine(AppContext.BaseDirectory, RECIPES, RECIPE), Path.Combine(directory.FullName, RECIPE));
            CheckProcess Pack() => CheckProcess.Dotnet(directory.FullName, Path.Combine(AppContext.BaseDirectory, APP),
                PACK, directory.FullName, directory.FullName, output);

            const string EXTENT = "\"byteLength\":", ALLOCATION_MESSAGE = "Verification allocated {0} bytes for a {1}-byte binary chunk.";
            var document = DOCUMENT.Replace(EXTENT + BUFFER_BYTES, EXTENT + binaryLength, StringComparison.Ordinal).PadRight(minimumJsonLength);
            File.WriteAllBytes(source, _File(document, binaryLength));
            Pack().ExpectExit(FIRST);
            using (var reader = new LocalBundleReader(output))
            {
                var start = GC.GetAllocatedBytesForCurrentThread();
                reader.Verify();
                var allocated = GC.GetAllocatedBytesForCurrentThread() - start;
                if (binaryLength > BUFFER_BYTES)
                    Assert.IsTrue(allocated < binaryLength, string.Format(ALLOCATION_MESSAGE, allocated, binaryLength));
            }

            var previous = File.ReadAllBytes(output);
            var invalid = _File(document.Replace(ORIGINAL, OFFSET + binaryLength, StringComparison.Ordinal), binaryLength);
            File.WriteAllBytes(source, invalid);
            var failed = Pack();
            failed.ExpectExit(SECOND);
            Assert.Contains(ID, failed.Error);
            CollectionAssert.AreEqual(previous, File.ReadAllBytes(output));

            using (var zip = ZipFile.Open(output, ZipArchiveMode.Update))
            {
                var entry = zip.GetEntry(INDEX)!;
                JsonNode catalog;
                using (var stream = entry.Open())
                    catalog = JsonNode.Parse(stream)!;
                var item = catalog[ITEMS]!.AsArray().Single()!;
                item[SHA] = Convert.ToHexString(SHA256.HashData(invalid));
                item[LENGTH] = invalid.Length;
                entry.Delete();
                using (var stream = zip.CreateEntry(INDEX).Open())
                    JsonSerializer.Serialize(stream, catalog);
                zip.GetEntry(DATA + ID + EXT)!.Delete();
                using var model = zip.CreateEntry(DATA + ID + EXT).Open();
                model.Write(invalid);
            }

            using var damaged = new LocalBundleReader(output);
            Assert.Contains(ID, Assert.ThrowsExactly<InvalidDataException>(damaged.Verify).Message);
        }
        finally { directory.Delete(recursive: true); }
    }
}
