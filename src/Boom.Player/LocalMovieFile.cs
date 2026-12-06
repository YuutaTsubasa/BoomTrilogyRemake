using Boom.Remake.Assets;
using Boom.Remake.Display.Media;

namespace Boom.Remake.Player;

internal sealed class AppleMovieSource(string path, TimeSpan seek) : IMovieSource
{
    private readonly AppleMovieVideo _video = AppleMovieDecoder.OpenVideo(path, seek);
    public Stream Output => _video.Output;
    public void Finish() => _video.Finish();
    public void Dispose() => _video.Dispose();
}

internal sealed class LocalMovieFile : IDisposable
{
    private const string INPUT = "movie.mp4";
    private static readonly string[] VIDEO = ["-map", "0:v:0", "-an", "-threads:v", "1", "-pix_fmt", "yuv420p", "-f", "yuv4mpegpipe"];
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
    public string FilePath { get; }
    private bool _disposed;

    private LocalMovieFile() => FilePath = Path.Combine(_directory.FullName, INPUT);

    public static LocalMovieFile? TryOpen(LocalBundleReader bundle, string id)
    {
        var movie = new LocalMovieFile();
        var verified = false;
        try
        {
            using (var output = File.Create(movie.FilePath))
            {
                if (!bundle.TryCopyMovieTo(id, output))
                    return null;
            }

            verified = true;
            return movie;
        }
        finally
        {
            if (!verified)
                movie.Dispose();
        }
    }

    public IMovieSource Video(TimeSpan seek = default) => AppleMovieDecoder.Supported
        ? new AppleMovieSource(FilePath, seek)
        : new MoviePipe(FilePath, VIDEO, seek);
    public MoviePipe Decode(string[] options) => new(FilePath, options);

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        File.Delete(FilePath);
        _directory.Delete();
    }
}
