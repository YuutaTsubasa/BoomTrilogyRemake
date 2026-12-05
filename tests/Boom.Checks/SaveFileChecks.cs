using System.Numerics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Boom.Remake.Engine;

namespace Boom.Checks;

[TestClass]
public sealed class SaveFileChecks
{
    private sealed class Checkpoint(string level, Vector3 position)
    {
        public string Level { get; } = level;
        public Vector3 Position { get; } = position;
    }

    private sealed class Payload(object value)
    {
        public object Value { get; } = value;
    }
    private const string SLOT = "slots/one.json", LEVEL = "shore";
    private const int FIRST = 0, SAVES = 32;
    private const string OLD_SAVE = """{"Version":1,"State":{"Level":"shore","Position":{"X":1,"Y":0,"Z":0}}}""";
    private const string UNKNOWN_VERSION = """{"Version":2,"State":{}}""", EMPTY_STATE = """{"Version":1,"State":null}""";
    private const string TRUNCATED = """{"Version":1,"State":""";
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void Cleanup() => _root.Delete(recursive: true);

    [TestMethod]
    public void CanResumeVersionOneWithVectorFieldsAndWriteTheNextCheckpoint()
    {
        var file = new SaveFile<Checkpoint>(Path.Combine(_root.FullName, SLOT));
        Assert.IsNull(file.Read());
        Directory.CreateDirectory(Path.GetDirectoryName(file.Path)!);
        File.WriteAllText(file.Path, OLD_SAVE);
        var previous = file.Read();
        Assert.IsNotNull(previous);
        Assert.AreEqual((LEVEL, Vector3.UnitX), (previous.Level, previous.Position));
        var moved = new Checkpoint(LEVEL, Vector3.UnitZ);
        file.Write(moved);
        var restored = new SaveFile<Checkpoint>(file.Path).Read();
        Assert.IsNotNull(restored);
        Assert.AreEqual((moved.Level, moved.Position), (restored.Level, restored.Position));
    }

    [TestMethod]
    [DataRow(UNKNOWN_VERSION)]
    [DataRow(EMPTY_STATE)]
    [DataRow("null")]
    public void IncompatibleSaveReportsAnError(string content)
    {
        var file = new SaveFile<Checkpoint>(Path.Combine(_root.FullName, SLOT));
        Directory.CreateDirectory(Path.GetDirectoryName(file.Path)!);
        File.WriteAllText(file.Path, content);
        Assert.ThrowsExactly<InvalidDataException>(() => file.Read());
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(TRUNCATED)]
    public void EmptyOrTruncatedSaveReportsInvalidDataAndRetainsTheParserError(string content)
    {
        var path = Path.Combine(_root.FullName, SLOT);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        var error = Assert.ThrowsExactly<InvalidDataException>(() => new SaveFile<Checkpoint>(path).Read());
        Assert.IsInstanceOfType<System.Text.Json.JsonException>(error.InnerException);
    }

    [TestMethod]
    public void ReadersOnlyObserveCompleteCheckpointsDuringConcurrentWrites()
    {
        var file = new SaveFile<Checkpoint>(Path.Combine(_root.FullName, SLOT));
        file.Write(new(LEVEL, Vector3.Zero));
        Parallel.For(FIRST, SAVES, index =>
        {
            file.Write(new(LEVEL, new Vector3(index)));
            var seen = file.Read();
            Assert.IsNotNull(seen);
            Assert.AreEqual(LEVEL, seen.Level);
            Assert.AreEqual(new Vector3(seen.Position.X), seen.Position);
        });
    }

    [TestMethod]
    public void FailedSerializationPreservesThePriorSlotAndRemovesTheTemporaryFile()
    {
        var file = new SaveFile<Payload>(Path.Combine(_root.FullName, SLOT));
        file.Write(new(LEVEL));
        var original = File.ReadAllBytes(file.Path);
        Assert.ThrowsExactly<NotSupportedException>(() => file.Write(new((Action)(() => { }))));
        CollectionAssert.AreEqual(original, File.ReadAllBytes(file.Path));
        CollectionAssert.AreEqual(new[] { file.Path }, Directory.GetFiles(Path.GetDirectoryName(file.Path)!));
    }
}
