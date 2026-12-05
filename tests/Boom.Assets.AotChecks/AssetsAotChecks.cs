using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Assets.AotChecks;

[TestClass]
public sealed class AssetsAotChecks
{
    private const int ONE = 1, RATE = 8000, MONO = 1;
    private const string TEMP_PREFIX = "boom-aot-checks-", HEX = "N";
    private const string CATALOG_ENTRY = "catalog.json";
    private const string SHARE_FILE = "share.boomshare", LOCAL_FILE = "local.boomassets", BAD_FILE = "bad.boomshare";
    private const string ORIGINAL_ID = "ui.greeting", ORIGINAL_ENTRY = "data/ui.greeting.txt", ORIGINAL_TEXT = "hello";
    private const string WAVE_ID = "sc.sfx.ring", WAVE_ENTRY = "data/sc.sfx.ring.wav";
    private const string EVENT_ID = "sc.sfx.ring.event", EVENT_ENTRY = "data/sc.sfx.ring.event.json";
    private const string BANK_NAME = "Global.fsb", SAMPLE_NAME = "ring";
    private const string EVENT_JSON = "{\"waveId\":\"sc.sfx.ring\",\"bank\":\"Global.fsb\",\"sample\":\"ring\",\"mode\":\"once\"}";
    private const string SHARE_CATALOG_TEMPLATE =
        "{{\"version\":1,\"mode\":\"share\",\"recipes\":[],\"items\":[{{\"id\":\"ui.greeting\",\"format\":\"txt\",\"length\":{0},\"sha256\":\"{1}\"}}]}}";
    private const string BAD_CATALOG_TEMPLATE =
        "{{\"version\":1,\"mode\":\"share\",\"unexpected\":true,\"recipes\":[],\"items\":[{{\"id\":\"ui.greeting\",\"format\":\"txt\",\"length\":{0},\"sha256\":\"{1}\"}}]}}";
    private const string LOCAL_CATALOG_TEMPLATE =
        "{{\"version\":1,\"mode\":\"local\",\"recipes\":[" +
        "{{\"version\":1,\"id\":\"sc.sfx.ring\",\"game\":\"sc\",\"kind\":\"sample\",\"source\":\"/Audio/Global.fsb\",\"format\":\"wav\",\"parameters\":{{\"selector\":\"ring\"}}}}," +
        "{{\"version\":1,\"id\":\"sc.sfx.ring.event\",\"game\":\"sc\",\"kind\":\"sound-event\",\"source\":\"/Audio/Global.fev\",\"format\":\"json\",\"parameters\":{{\"selector\":\"ring_ev\",\"waveId\":\"sc.sfx.ring\"}}}}" +
        "],\"items\":[" +
        "{{\"id\":\"sc.sfx.ring\",\"format\":\"wav\",\"length\":{0},\"sha256\":\"{1}\"}}," +
        "{{\"id\":\"sc.sfx.ring.event\",\"format\":\"json\",\"length\":{2},\"sha256\":\"{3}\"}}" +
        "]}}";
    private static readonly short[] SAMPLES = [1, 2, 3];

    [TestMethod]
    public void ReflectionSerializationIsDisabledInThisTestAssembly()
    {
        Assert.IsFalse(JsonSerializer.IsReflectionEnabledByDefault);
        Assert.ThrowsExactly<InvalidOperationException>(() => JsonSerializer.Serialize(new { Value = ONE }));
    }

    [TestMethod]
    public void ReadsAndVerifiesShareAndLocalBundlesWithoutJsonReflection()
    {
        var root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), TEMP_PREFIX + Guid.NewGuid().ToString(HEX))).FullName;
        try
        {
            var greetingBytes = Encoding.UTF8.GetBytes(ORIGINAL_TEXT);
            var greetingSha = _Sha256(greetingBytes);
            var sharePath = Path.Combine(root, SHARE_FILE);
            _WriteArchive(sharePath, [
                (CATALOG_ENTRY, Encoding.UTF8.GetBytes(string.Format(SHARE_CATALOG_TEMPLATE, greetingBytes.Length, greetingSha))),
                (ORIGINAL_ENTRY, greetingBytes)
            ]);
            using (var share = new ShareBundleReader(sharePath))
                Assert.AreEqual(ORIGINAL_TEXT, Encoding.UTF8.GetString(share.ReadOriginal(ORIGINAL_ID)));

            var badPath = Path.Combine(root, BAD_FILE);
            _WriteArchive(badPath, [
                (CATALOG_ENTRY, Encoding.UTF8.GetBytes(string.Format(BAD_CATALOG_TEMPLATE, greetingBytes.Length, greetingSha))),
                (ORIGINAL_ENTRY, greetingBytes)
            ]);
            Assert.ThrowsExactly<JsonException>(() =>
            {
                using var _ = new ShareBundleReader(badPath);
            });

            var waveBytes = _WaveBytes();
            var eventBytes = Encoding.UTF8.GetBytes(EVENT_JSON);
            var localPath = Path.Combine(root, LOCAL_FILE);
            var localCatalog = string.Format(LOCAL_CATALOG_TEMPLATE, waveBytes.Length, _Sha256(waveBytes), eventBytes.Length, _Sha256(eventBytes));
            _WriteArchive(localPath, [
                (CATALOG_ENTRY, Encoding.UTF8.GetBytes(localCatalog)),
                (WAVE_ENTRY, waveBytes),
                (EVENT_ENTRY, eventBytes)
            ]);
            using var local = new LocalBundleReader(localPath);
            local.Verify();
            Assert.IsTrue(local.TryReadSoundEvent(EVENT_ID, out var sound));
            Assert.AreEqual(WAVE_ID, sound.Event.WaveId);
            Assert.AreEqual(BANK_NAME, sound.Event.Bank);
            Assert.AreEqual(SAMPLE_NAME, sound.Event.Sample);
            Assert.AreEqual(PcmEventMode.Once, sound.Event.Mode);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static byte[] _WaveBytes()
    {
        using var stream = new MemoryStream();
        PcmWaveWriter.Write(stream, RATE, MONO, SAMPLES);
        return stream.ToArray();
    }

    private static string _Sha256(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static void _WriteArchive(string path, (string Name, byte[] Data)[] entries)
    {
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        Array.ForEach(entries, item =>
        {
            using var entry = archive.CreateEntry(item.Name).Open();
            entry.Write(item.Data);
        });
    }
}
