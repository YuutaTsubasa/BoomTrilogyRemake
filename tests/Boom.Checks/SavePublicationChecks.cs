using System.Diagnostics;
using System.Security.Cryptography;
using Boom.Remake.Engine;
using Boom.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class SavePublicationChecks
{
    private sealed class Worker(string directory, string command) : IDisposable
    {
        private const string DOTNET = "dotnet";
        public Process Process { get; } = System.Diagnostics.Process.Start(new ProcessStartInfo(DOTNET)
        {
            WorkingDirectory = directory,
            ArgumentList = { typeof(SaveWorker).Assembly.Location, command },
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        }) ?? throw new InvalidOperationException("Could not start the save worker.");

        public Task<string?> ReadLine() => Process.StandardOutput.ReadLineAsync().WaitAsync(DEADLINE);

        public async Task Finish()
        {
            await Process.WaitForExitAsync().WaitAsync(DEADLINE);
            Assert.AreEqual(SUCCESS, Process.ExitCode, await Process.StandardError.ReadToEndAsync());
        }

        public void Dispose()
        {
            if (!Process.HasExited)
                Process.Kill();

            Process.WaitForExit();
            Process.Dispose();
        }
    }

    private const string OLD = "previous checkpoint", NEW = "new checkpoint";
    private const string EARLY_PUBLICATION = "The writer finished while the archive still held the slot.";
    private const int SUCCESS = 0, OBSERVE_WAIT_MS = 500, DEADLINE_SECONDS = 20;
    private const int SNAPSHOT_LIMIT = 1024 * 1024, OVER_LIMIT = SNAPSHOT_LIMIT + 1;
    private const char JSON_WHITESPACE = ' ';
    private static readonly TimeSpan DEADLINE = TimeSpan.FromSeconds(DEADLINE_SECONDS);
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory();

    [TestCleanup]
    public void Cleanup() => _root.Delete(recursive: true);

    [TestMethod]
    [DataRow(SNAPSHOT_LIMIT, true)]
    [DataRow(OVER_LIMIT, false)]
    public async Task ReaderKeepsItsCheckpointAcrossPublication(int length, bool canPublishDuringRead)
    {
        var slot = new SaveFile<string>(Path.Combine(_root.FullName, SaveWorker.SLOT));
        var checkpoint = new SaveFile<string>(Path.Combine(_root.FullName, SaveWorker.CHECKPOINT));
        slot.Write(OLD);
        checkpoint.Write(NEW);
        using (var padding = new StreamWriter(slot.Path, append: true))
            padding.Write(new string(JSON_WHITESPACE, length - (int)new FileInfo(slot.Path).Length));

        var original = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(slot.Path)));

        using var reader = new Worker(_root.FullName, SaveWorker.READ);
        Assert.AreEqual(SaveWorker.OPENED, await reader.ReadLine());
        using var writer = new Worker(_root.FullName, SaveWorker.WRITE);
        Assert.AreEqual(SaveWorker.STAGED, await writer.ReadLine());
        var published = writer.Finish();
        if (canPublishDuringRead)
        {
            await published;
            Assert.AreEqual(NEW, slot.Read());
        }
        else
            Assert.IsFalse(writer.Process.WaitForExit(OBSERVE_WAIT_MS));

        await reader.Process.StandardInput.WriteLineAsync(SaveWorker.CONTINUE);
        Assert.AreEqual(original, await reader.ReadLine());
        await reader.Finish();
        await published;
        Assert.AreEqual(NEW, slot.Read());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task NewCheckpointSurvivesArchiveInAnotherProcess(bool interruptArchive)
    {
        var slot = new SaveFile<string>(Path.Combine(_root.FullName, SaveWorker.SLOT));
        var backup = new SaveFile<string>(Path.Combine(_root.FullName, SaveWorker.BACKUP));
        var checkpoint = new SaveFile<string>(Path.Combine(_root.FullName, SaveWorker.CHECKPOINT));
        slot.Write(OLD);
        checkpoint.Write(NEW);
        var fingerprint = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(slot.Path)));

        using var archive = new Worker(_root.FullName, SaveWorker.ARCHIVE);
        Assert.AreEqual(fingerprint, await archive.ReadLine());
        using var writer = new Worker(_root.FullName, SaveWorker.WRITE);
        Assert.AreEqual(SaveWorker.STAGED, await writer.ReadLine());
        Assert.IsFalse(writer.Process.WaitForExit(OBSERVE_WAIT_MS), EARLY_PUBLICATION);

        if (interruptArchive)
            archive.Process.Kill();
        else
        {
            await archive.Process.StandardInput.WriteLineAsync(fingerprint);
            await archive.Finish();
        }

        await writer.Finish();
        Assert.AreEqual(NEW, slot.Read());
        Assert.AreEqual(interruptArchive ? null : OLD, backup.Read());
    }
}
