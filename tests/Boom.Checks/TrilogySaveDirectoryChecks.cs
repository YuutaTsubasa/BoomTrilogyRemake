using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class TrilogySaveDirectoryChecks
{
    private const string TRIED = "BoomTriedRemake", TRILOGY = "BoomTrilogyRemake", SAVES = "saves", CRYSTAL = "crystal";
    private const string ORIGINAL = "legacy checkpoint", UPDATED = "new checkpoint", EXTRA = "unrelated.json";
    private const string LYRIC = "lyric.json", FIRE_ICE = "fire-ice-3.json";
    private const int SECOND = 1;
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory();

    private string Legacy => Directory.CreateDirectory(Path.Combine(_root.FullName, TRIED, SAVES)).FullName;
    private string Destination => Path.Combine(_root.FullName, TRILOGY, SAVES);

    [TestCleanup]
    public void Cleanup() => _root.Delete(recursive: true);

    [TestMethod]
    public void FirstLaunchCopiesActiveSlotsAndArchiveOnlyAffectsTrilogy()
    {
        var oldSlot = new SaveSlotFiles(Legacy, CRYSTAL, SECOND);
        File.WriteAllText(oldSlot.Path, ORIGINAL);
        var oldBackup = oldSlot.Archive(oldSlot.Fingerprint()!)!;
        File.WriteAllText(oldSlot.Path, UPDATED);
        File.WriteAllText(Path.Combine(Legacy, LYRIC), ORIGINAL);
        File.WriteAllText(Path.Combine(Legacy, FIRE_ICE), ORIGINAL);
        File.WriteAllText(Path.Combine(Legacy, EXTRA), ORIGINAL);
        Directory.CreateDirectory(Destination);

        Assert.AreEqual(Destination, TrilogySaveDirectory.Open(_root.FullName));
        var imported = new SaveSlotFiles(Destination, CRYSTAL, SECOND);
        Assert.AreEqual(oldSlot.Fingerprint(), imported.Fingerprint());
        Assert.AreEqual(ORIGINAL, File.ReadAllText(Path.Combine(Destination, LYRIC)));
        Assert.AreEqual(ORIGINAL, File.ReadAllText(Path.Combine(Destination, FIRE_ICE)));
        Assert.IsFalse(File.Exists(Path.Combine(Destination, Path.GetFileName(oldBackup))));
        Assert.IsFalse(File.Exists(Path.Combine(Destination, EXTRA)));
        Assert.IsNotNull(imported.Archive(imported.Fingerprint()!));

        TrilogySaveDirectory.Open(_root.FullName);
        Assert.IsFalse(imported.Occupied);
        Assert.AreEqual(UPDATED, File.ReadAllText(oldSlot.Path));
        Assert.AreEqual(ORIGINAL, File.ReadAllText(oldBackup));
    }

    [TestMethod]
    public void InitializedEmptyDirectoryDoesNotImportLaterSaves()
    {
        TrilogySaveDirectory.Open(_root.FullName);
        File.WriteAllText(Path.Combine(Legacy, LYRIC), ORIGINAL);
        TrilogySaveDirectory.Open(_root.FullName);
        Assert.IsFalse(File.Exists(Path.Combine(Destination, LYRIC)));
    }

    [TestMethod]
    public void ExistingTrilogyProgressTakesPrecedence()
    {
        Directory.CreateDirectory(Destination);
        File.WriteAllText(Path.Combine(Destination, LYRIC), UPDATED);
        File.WriteAllText(Path.Combine(Legacy, LYRIC), ORIGINAL);
        File.WriteAllText(Path.Combine(Legacy, FIRE_ICE), ORIGINAL);
        TrilogySaveDirectory.Open(_root.FullName);
        Assert.AreEqual(UPDATED, File.ReadAllText(Path.Combine(Destination, LYRIC)));
        Assert.IsFalse(File.Exists(Path.Combine(Destination, FIRE_ICE)));
    }

    [TestMethod]
    public void RetryAfterReadFailureCompletesRemainingSlots()
    {
        var source = new SaveSlotFiles(Legacy, CRYSTAL, SECOND);
        File.WriteAllText(Path.Combine(Legacy, LYRIC), ORIGINAL);
        File.WriteAllText(source.Path, ORIGINAL);
        using (File.Open(source.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.ThrowsExactly<IOException>(() => TrilogySaveDirectory.Open(_root.FullName));

        File.WriteAllText(Path.Combine(Legacy, LYRIC), UPDATED);
        TrilogySaveDirectory.Open(_root.FullName);
        Assert.AreEqual(ORIGINAL, File.ReadAllText(Path.Combine(Destination, LYRIC)));
        Assert.AreEqual(source.Fingerprint(), new SaveSlotFiles(Destination, CRYSTAL, SECOND).Fingerprint());
    }
}
