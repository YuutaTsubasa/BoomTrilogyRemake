using Boom.Remake.Engine;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class SaveSlotFilesChecks
{
    private const string CRYSTAL = "crystal", OLDER = "old progress", NEWER = "new progress", MISSING = "missing";
    private const int FIRST = 0, SECOND = 1, THIRD = 2;
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void Cleanup() => _root.Delete(recursive: true);

    [TestMethod]
    [DataRow("lyric", FIRST, "lyric.json")]
    [DataRow(CRYSTAL, SECOND, "crystal-2.json")]
    [DataRow("fire-ice", THIRD, "fire-ice-3.json")]
    public void ExistingNamesRemainAddressable(string game, int index, string file)
    {
        var slot = new SaveSlotFiles(_root.FullName, game, index);
        Assert.AreEqual(Path.Combine(_root.FullName, file), slot.Path);
        Assert.IsFalse(slot.Occupied);
        Assert.IsNull(slot.Fingerprint());
    }

    [TestMethod]
    [DataRow("../elsewhere", FIRST)]
    [DataRow(CRYSTAL, -1)]
    [DataRow(CRYSTAL, 3)]
    public void RejectsArbitraryNamesAndInvalidIndices(string key, int index) =>
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SaveSlotFiles(_root.FullName, key, index));

    [TestMethod]
    public void ArchiveKeepsTheSelectedBytesAndLeavesTheOtherSlotsAlone()
    {
        var first = new SaveSlotFiles(_root.FullName, CRYSTAL, FIRST);
        var selected = new SaveSlotFiles(_root.FullName, CRYSTAL, THIRD);
        File.WriteAllText(first.Path, NEWER);
        File.WriteAllText(selected.Path, OLDER);
        var fingerprint = selected.Fingerprint()!;
        var backup = selected.Archive(fingerprint);
        Assert.IsNotNull(backup);
        Assert.AreEqual(_root.FullName, Path.GetDirectoryName(backup));
        Assert.AreEqual(OLDER, File.ReadAllText(backup));
        Assert.IsFalse(selected.Occupied);
        Assert.IsNull(selected.Archive(fingerprint));
        File.WriteAllText(selected.Path, NEWER);
        var secondBackup = selected.Archive(selected.Fingerprint()!);
        Assert.IsNotNull(secondBackup);
        Assert.AreNotEqual(backup, secondBackup);
        Assert.AreEqual(OLDER, File.ReadAllText(backup));
        Assert.AreEqual(NEWER, File.ReadAllText(first.Path));
    }

    [TestMethod]
    public void ACheckpointWrittenDuringConfirmationStaysInItsSlot()
    {
        var selected = new SaveSlotFiles(_root.FullName, CRYSTAL, SECOND);
        var writer = new SaveFile<string>(selected.Path);
        writer.Write(OLDER);
        var fingerprint = selected.Fingerprint()!;
        writer.Write(NEWER);
        Assert.IsNull(selected.Archive(fingerprint));
        Assert.AreEqual(NEWER, writer.Read());
        CollectionAssert.AreEqual(new[] { selected.Path }, Directory.GetFiles(_root.FullName));
    }

    [TestMethod]
    public void CheckingAnAbsentSlotDoesNotCreateADirectory()
    {
        var missing = Path.Combine(_root.FullName, MISSING);
        var selected = new SaveSlotFiles(missing, CRYSTAL, FIRST);
        Assert.IsNull(selected.Archive(OLDER));
        Assert.IsFalse(Directory.Exists(missing));
    }
}
