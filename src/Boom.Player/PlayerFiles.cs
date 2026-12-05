namespace Boom.Remake.Player;

internal static class PlayerFiles
{
    private const int COMMAND = 0;

    public static string Directory { get; } = _InstallDirectory();

    private static string _InstallDirectory()
    {
        var entry = Environment.GetCommandLineArgs()[COMMAND];
        return Path.GetDirectoryName(Path.IsPathFullyQualified(entry) ? entry : Environment.ProcessPath) ?? AppContext.BaseDirectory;
    }
}
