using Boom.Remake.IO;

namespace Boom.Remake.Engine;

public static class TrilogySaveDirectory
{
    private const string TRILOGY = "BoomTrilogyRemake", TRIED = "BoomTriedRemake", SAVES = "saves";
    private const string PENDING = ".tried-importing", FINISHED = ".tried-imported";
    private const int FIRST = 0;

    public static string Open(string appData)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appData);
        var directory = Directory.CreateDirectory(Path.Combine(appData, TRILOGY, SAVES));
        var finished = Path.Combine(directory.FullName, FINISHED);
        using var publication = AtomicFile.Publication.Acquire();
        if (File.Exists(finished))
            return directory.FullName;

        var pending = Path.Combine(directory.FullName, PENDING);
        if (!File.Exists(pending) && directory.EnumerateFileSystemInfos().Any())
        {
            File.WriteAllBytes(finished, []);
            return directory.FullName;
        }

        File.WriteAllBytes(pending, []);
        var legacy = Path.Combine(appData, TRIED, SAVES);
        SaveSlotFiles.GameKeys.ForEach(game =>
            Array.ForEach(Enumerable.Range(FIRST, TrilogyMenu.FILES).ToArray(), slot => _Copy(legacy, directory.FullName, game, slot)));
        File.Move(pending, finished);
        return directory.FullName;
    }

    private static void _Copy(string source, string directory, string game, int index)
    {
        var slot = new SaveSlotFiles(directory, game, index);
        if (slot.Occupied)
            return;

        AtomicFile.Read(new SaveSlotFiles(source, game, index).Path, input =>
        {
            AtomicFile.Write(slot.Path, output => input.CopyTo(output));
            return slot;
        });
    }
}
