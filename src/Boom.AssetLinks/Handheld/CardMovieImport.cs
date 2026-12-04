using System.ComponentModel;
using System.Diagnostics;

namespace Boom.Remake.Assets.Handheld;

internal static class CardMovieImport
{
    private const string FFMPEG = "ffmpeg", INPUT = "source.moflex", OUTPUT = "opening.mp4";
    private const int SUCCESS = 0;
    private static readonly string[] INPUT_OPTIONS = ["-nostdin", "-v", "error", "-threads", "1", "-i"];
    private static readonly string[] MP4_OPTIONS = ["-map", "0:v:0", "-map", "0:a", "-c:v", "libx264", "-threads:v", "1", "-crf", "18",
        "-pix_fmt", "yuv420p", "-c:a", "aac", "-movflags", "+faststart", "-f", "mp4"];

    public static void Write(CardAssetReader card, string path, Stream output)
    {
        var temporary = Directory.CreateTempSubdirectory();
        var source = Path.Combine(temporary.FullName, INPUT);
        var movie = Path.Combine(temporary.FullName, OUTPUT);
        try
        {
            using (var input = File.Create(source))
                card.CopyTo(path, input);

            var start = new ProcessStartInfo(FFMPEG) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
            Array.ForEach<string>([..INPUT_OPTIONS, source, ..MP4_OPTIONS, movie], start.ArgumentList.Add);
            using var process = _Start(start);
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != SUCCESS)
                throw new InvalidDataException($"FFmpeg could not convert {path}: {error.Trim()}");

            using var encoded = File.OpenRead(movie);
            encoded.CopyTo(output);
        }
        finally
        {
            File.Delete(source);
            File.Delete(movie);
            temporary.Delete();
        }
    }

    private static Process _Start(ProcessStartInfo start)
    {
        try { return Process.Start(start) ?? throw new IOException("Could not start FFmpeg."); }
        catch (Win32Exception e) { throw new IOException("Movie import requires FFmpeg on PATH with Mobiclip, H.264 and AAC support.", e); }
    }
}
