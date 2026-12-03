using System.ComponentModel;
using System.Diagnostics;

namespace Boom.Remake.Player;

internal sealed class MoviePipe : IDisposable
{
    private const string FFMPEG = "ffmpeg";
    private const int OK = 0;
    private const string OUTPUT = "pipe:1";
    private static readonly string[] INPUT = ["-nostdin", "-v", "error", "-threads", "1", "-protocol_whitelist", "file,pipe", "-f", "mov", "-i"];
    private readonly Process _process;
    private readonly Task<string> _error;
    private bool _disposed;
    public Stream Output => _process.StandardOutput.BaseStream;

    public MoviePipe(string input, string[] options)
    {
        var info = new ProcessStartInfo(FFMPEG)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        Array.ForEach<string>([..INPUT, input, ..options, OUTPUT], info.ArgumentList.Add);
        try { _process = Process.Start(info) ?? throw new IOException("Could not open the FFmpeg movie decoder."); }
        catch (Win32Exception e) { throw new IOException("Opening movie playback requires FFmpeg on PATH.", e); }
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
