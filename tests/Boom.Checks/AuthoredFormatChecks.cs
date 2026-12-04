using System.Security.Cryptography;
using System.Text.Json;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class AuthoredFormatChecks
{
    private const string PACK_SHARE = "pack-share", PACK_LOCAL = "pack-local", SHARE = "authored.boomshare", LOCAL = "authored.assets.zip";
    private const string MANIFEST = "share.json", ORIGINAL = "original", RECIPE = "swatch.asset.json", SWATCH = "sc.fixture.swatch";
    private const string PREFIX = "asset-", PNG = "png", DOT = ".";
    private const int VERSION = 1, SUCCESS = 0, FAILURE = 1;
    private static readonly string[] EXTENSIONS = ["txt", "ttf", "ogg", "webp"];
    private static readonly string APP = Path.Combine(AppContext.BaseDirectory, "Boom.AssetLinks.dll");

    [TestMethod]
    public void PreservesAuthoredBytesInBothBundlesAndRejectsThemAsRecipeOutputs()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var originals = folder.CreateSubdirectory(ORIGINAL);
            var approved = new Dictionary<string, string>();
            Array.ForEach(EXTENSIONS, format =>
            {
                var id = PREFIX + format;
                var bytes = _Payload(format);
                File.WriteAllBytes(Path.Combine(originals.FullName, id + DOT + format.ToUpperInvariant()), bytes);
                approved.Add(id, Convert.ToHexString(SHA256.HashData(bytes)));
            });

            File.WriteAllText(Path.Combine(folder.FullName, MANIFEST), JsonSerializer.Serialize(new { version = VERSION, items = approved }));
            var recipe = Path.Combine(folder.FullName, RECIPE);
            File.WriteAllText(recipe, _Recipe(PNG));
            File.WriteAllBytes(Path.Combine(folder.FullName, SWATCH + DOT + PNG), _Payload(PNG));
            CheckProcess.Dotnet(folder.FullName, APP, PACK_SHARE, folder.FullName, SHARE, MANIFEST).ExpectExit(SUCCESS);
            CheckProcess.Dotnet(folder.FullName, APP, PACK_LOCAL, folder.FullName, folder.FullName, LOCAL, MANIFEST).ExpectExit(SUCCESS);
            using var share = new ShareBundleReader(Path.Combine(folder.FullName, SHARE));
            using var local = new LocalBundleReader(Path.Combine(folder.FullName, LOCAL));
            const string VERIFY_SHARE = "verify-share";
            CheckProcess.Dotnet(folder.FullName, APP, VERIFY_SHARE, SHARE).ExpectExit(SUCCESS);
            local.Verify();
            Array.ForEach(EXTENSIONS, format =>
            {
                var id = PREFIX + format;
                CollectionAssert.AreEqual(_Payload(format), share.ReadOriginal(id));
                CollectionAssert.AreEqual(_Payload(format), local.Read(id));
                File.WriteAllText(recipe, _Recipe(format));
                CheckProcess.Dotnet(folder.FullName, APP, folder.FullName).ExpectExit(FAILURE);
            });
        }
        finally { folder.Delete(recursive: true); }
    }

    private static byte[] _Payload(string format) => [.. System.Text.Encoding.UTF8.GetBytes(format), byte.MinValue, byte.MaxValue];

    private static string _Recipe(string format)
    {
        const string GAME = "sc", KIND = "image", SOURCE = "/Fixture/swatch.png";
        return JsonSerializer.Serialize(new { version = VERSION, id = SWATCH, game = GAME, kind = KIND, source = SOURCE, format, parameters = new { } });
    }
}
