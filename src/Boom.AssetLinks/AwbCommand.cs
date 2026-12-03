using System.Globalization;
using System.IO.MemoryMappedFiles;

namespace Boom.Remake.Assets;

internal static class AwbCommand
{
    public const string LIST = "list-awb", READ = "read-awb";
    private const int START = 0;

    public static int Usage()
    {
        const int FAILURE = 1;
        Console.Error.WriteLine("CRI wave banks: list-awb <bank> | read-awb <bank> <wave ID>");
        return FAILURE;
    }

    public static void Run(string path, string? id = null)
    {
        using var file = File.OpenRead(path);
        var index = Afs2Bank.Read(file);
        if (id == null)
        {
            Array.ForEach(index.Tracks.ToArray(), item => Console.WriteLine($"{item.Id}\t{item.Offset}\t{item.Length}"));
            return;
        }

        if (!uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            throw new InvalidDataException("Expected an unsigned decimal wave ID.");

        var track = index.Find(number);
        if (track.Length == START)
            return;

        using var map = MemoryMappedFile.CreateFromFile(file, null, START, MemoryMappedFileAccess.Read, HandleInheritability.None, true);
        using var audio = map.CreateViewStream(track.Offset, track.Length, MemoryMappedFileAccess.Read);
        using var output = Console.OpenStandardOutput();
        audio.CopyTo(output);
    }
}
