namespace Boom.Remake.Assets;

internal static class LocalCommands
{
    public const string PACK = "pack-local", VERIFY = "verify-local", READ = "read-local";

    public static void Verify(string path)
    {
        using var reader = new LocalBundleReader(path);
        reader.Verify();
        Console.WriteLine($"Verified all runtime assets in {path}.");
    }

    public static void Read(string path, string id)
    {
        using var reader = new LocalBundleReader(path);
        var bytes = reader.Read(id);
        using var output = Console.OpenStandardOutput();
        output.Write(bytes);
    }
}
