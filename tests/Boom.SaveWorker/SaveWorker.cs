using System.Security.Cryptography;
using Boom.Remake.IO;

namespace Boom.Testing;

public static class SaveWorker
{
    public const string ARCHIVE = "archive", WRITE = "write", STAGED = "staged";
    public const string READ = "read", OPENED = "opened", CONTINUE = "continue";
    public const string SLOT = "slot.json", BACKUP = "archive.json", CHECKPOINT = "checkpoint.json";
    private const int SUCCESS = 0, FAILED = 1;

    public static int Main(string[] args)
    {
        try
        {
            _Run(args);
            return SUCCESS;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(error.Message);
            return FAILED;
        }
    }

    private static void _Run(string[] args)
    {
        if (args is [READ])
        {
            var fingerprint = AtomicFile.Read(SLOT, _ReadSnapshot) ?? throw new FileNotFoundException("Missing save slot.");
            Console.WriteLine(fingerprint);
            return;
        }

        if (args is [ARCHIVE])
        {
            if (!AtomicFile.MoveIf(SLOT, BACKUP, _Confirm))
                throw new InvalidDataException("Slot contents changed before confirmation.");

            return;
        }

        if (args is not [WRITE])
            throw new ArgumentException("Expected archive, read or write.");

        AtomicFile.Write(SLOT, output =>
        {
            output.Write(File.ReadAllBytes(CHECKPOINT));
            output.Flush(flushToDisk: true);
            Console.WriteLine(STAGED);
        });
    }

    private static bool _Confirm(Stream slot)
    {
        var fingerprint = Convert.ToHexString(SHA256.HashData(slot));
        Console.WriteLine(fingerprint);
        return Console.ReadLine() == fingerprint;
    }

    private static string _ReadSnapshot(Stream slot)
    {
        Console.WriteLine(OPENED);
        if (Console.ReadLine() != CONTINUE)
            throw new IOException("Snapshot read was interrupted.");

        return Convert.ToHexString(SHA256.HashData(slot));
    }
}
