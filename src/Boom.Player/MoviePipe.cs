using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace Boom.Remake.Player;

internal interface IMovieSource : IDisposable
{
    Stream Output { get; }
    void Finish();
}

internal sealed class MoviePipe : IMovieSource
{
    private const string FFMPEG = "ffmpeg";
    private const string WINDOWS_DECODER = "ffmpeg.exe";
    private const int OK = 0;
    private const string SEEK = "-ss", INPUT_PATH = "-i", ROUND_TRIP = "R";
    private const string OUTPUT = "pipe:1";
    private static readonly string[] INPUT = ["-nostdin", "-v", "error", "-threads", "1", "-protocol_whitelist", "file,pipe", "-f", "mov"];
    private readonly Process _process;
    private readonly Task<string> _error;
    private bool _disposed;
    public Stream Output => _process.StandardOutput.BaseStream;

    public MoviePipe(string input, string[] options, TimeSpan seek = default)
    {
        var packaged = Path.Combine(PlayerFiles.Directory, OperatingSystem.IsWindows() ? WINDOWS_DECODER : FFMPEG);
        var info = new ProcessStartInfo(File.Exists(packaged) ? packaged : FFMPEG)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        string[] position = seek > TimeSpan.Zero ? [SEEK, seek.TotalSeconds.ToString(ROUND_TRIP, CultureInfo.InvariantCulture)] : [];
        Array.ForEach<string>([..INPUT, ..position, INPUT_PATH, input, ..options, OUTPUT], info.ArgumentList.Add);
        try { _process = Process.Start(info) ?? throw new IOException("Could not open the FFmpeg movie decoder."); }
        catch (Win32Exception e) { throw new IOException($"Could not start movie decoder '{info.FileName}'. Place FFmpeg beside the player or install it on PATH.", e); }

        _error = _process.StandardError.ReadToEndAsync();
    }

    public void Finish()
    {
        _process.WaitForExit();
        var error = _error.GetAwaiter().GetResult();
        if (_process.ExitCode != OK)
            throw new InvalidDataException($"Movie decoder failed: {error.Trim()}");
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        try
        {
            if (!_process.HasExited)
            {
                try { _process.Kill(); }
                catch (InvalidOperationException) when (_process.HasExited) { }
            }

            _process.WaitForExit();
            _error.GetAwaiter().GetResult();
        }
        finally { _process.Dispose(); }
    }
}
