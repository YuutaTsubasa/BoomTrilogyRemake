namespace Boom.Remake.Player;

internal sealed class LocalMovieFile : IDisposable
{
    private const string INPUT = "movie.mp4";
    private static readonly string[] VIDEO = ["-map", "0:v:0", "-an", "-threads:v", "1", "-pix_fmt", "yuv420p", "-f", "yuv4mpegpipe"];
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
    private readonly string _path;
    private bool _disposed;

    public LocalMovieFile(byte[] bytes)
    {
        _path = Path.Combine(_directory.FullName, INPUT);
        try { File.WriteAllBytes(_path, bytes); }
        catch { Dispose(); throw; }
    }

    public MoviePipe Video(TimeSpan seek = default) => new(_path, VIDEO, seek);
    public MoviePipe Decode(string[] options) => new(_path, options);

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        File.Delete(_path);
        _directory.Delete();
    }
}
