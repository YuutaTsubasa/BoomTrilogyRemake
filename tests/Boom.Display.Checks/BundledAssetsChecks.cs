using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class BundledAssetsChecks
{
    private const string TEMP_PREFIX = "boom-bundled-assets-", HEX = "N";
    private const string CONTENTS = "Contents", MACOS = "MacOS", RESOURCES = "Resources";
    private const string PSN_ARG = "-psn_0_12345", EXPLICIT_CMD = "play-lyric", EXPLICIT_BUNDLE = "other.boomassets";

    [TestMethod]
    public void FindsMacOsBundleResourcesAndResolvesNoArgAndFinderPsnLaunchToMenu()
    {
        var root = _TempDirectory();
        try
        {
            var macOs = Directory.CreateDirectory(Path.Combine(root, CONTENTS, MACOS)).FullName;
            var resources = Directory.CreateDirectory(Path.Combine(root, CONTENTS, RESOURCES)).FullName;
            Assert.IsNull(BundledAssets.FindDefault(macOs));
            CollectionAssert.AreEqual(Array.Empty<string>(), BundledAssets.DefaultMenuArgs([], macOs));
            CollectionAssert.AreEqual(Array.Empty<string>(), BundledAssets.DefaultMenuArgs([PSN_ARG], macOs));

            var bundle = Path.Combine(resources, BundledAssets.BUNDLE_FILE);
            File.WriteAllBytes(bundle, []);
            Assert.AreEqual(bundle, BundledAssets.FindDefault(macOs));
            CollectionAssert.AreEqual(new[] { BundledAssets.MENU, bundle }, BundledAssets.DefaultMenuArgs([], macOs));
            CollectionAssert.AreEqual(new[] { BundledAssets.MENU, bundle }, BundledAssets.DefaultMenuArgs([PSN_ARG], macOs));

            string[] explicitArgs = [EXPLICIT_CMD, EXPLICIT_BUNDLE];
            CollectionAssert.AreEqual(explicitArgs, BundledAssets.DefaultMenuArgs(explicitArgs, macOs));
            CollectionAssert.AreEqual(explicitArgs, BundledAssets.DefaultMenuArgs([PSN_ARG, EXPLICIT_CMD, EXPLICIT_BUNDLE], macOs));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void PrefersAdjacentBundleOverParentResourcesBundle()
    {
        var root = _TempDirectory();
        try
        {
            var macOs = Directory.CreateDirectory(Path.Combine(root, CONTENTS, MACOS)).FullName;
            var resources = Directory.CreateDirectory(Path.Combine(root, CONTENTS, RESOURCES)).FullName;
            var resourcesBundle = Path.Combine(resources, BundledAssets.BUNDLE_FILE);
            var adjacentBundle = Path.Combine(macOs, BundledAssets.BUNDLE_FILE);
            File.WriteAllBytes(resourcesBundle, []);
            File.WriteAllBytes(adjacentBundle, []);
            Assert.AreEqual(adjacentBundle, BundledAssets.FindDefault(macOs));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void PublishedBundleWinsAndOlderNamesStillOpenTheMenu()
    {
        var root = _TempDirectory();
        try
        {
            var legacy = Path.Combine(root, BundledAssets.LEGACY_BUNDLE);
            File.WriteAllBytes(legacy, []);
            CollectionAssert.AreEqual(new[] { BundledAssets.MENU, legacy }, BundledAssets.DefaultMenuArgs([], root));
            var packaged = Path.Combine(root, BundledAssets.PACKAGED_BUNDLE);
            File.WriteAllBytes(packaged, []);
            Assert.AreEqual(packaged, BundledAssets.FindDefault(root));
            var published = Path.Combine(root, BundledAssets.BUNDLE_FILE);
            File.WriteAllBytes(published, []);
            Assert.AreEqual(published, BundledAssets.FindDefault(root));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static string _TempDirectory() =>
        Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), TEMP_PREFIX + Guid.NewGuid().ToString(HEX))).FullName;
}
