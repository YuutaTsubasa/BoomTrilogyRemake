namespace Boom.Remake.Assets;

internal static class LocalCommands
{
    public const string PACK = "pack-local", VERIFY = "verify-local", READ = "read-local", HELP = "--help";

    public static int Usage()
    {
        const int FAILURE = 1;
        Console.Error.WriteLine($"Usage: Boom.AssetLinks pack-local <recipe directory> <imported directory> [output{LocalBundleReader.EXTENSION} [share.json]] | verify-local <bundle> | read-local <bundle> <id>");
        Console.Error.WriteLine($"       Boom.AssetLinks pack-local <source{ShareBundle.EXTENSION}> <imported directory> [output{LocalBundleReader.EXTENSION}]");
        return FAILURE;
    }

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
