using System.ComponentModel;
using System.Diagnostics;

namespace Boom.Remake.Assets.WiiU;

internal static class BinkMovieImport
{
    private const int SUCCESS = 0;
    private const string DECODER = "boom-bink-video", ENCODER = "ffmpeg", INPUT = "source.bk2", OUTPUT = "movie.mp4";

    private static readonly string[] INPUT_OPTIONS = ["-nostdin", "-v", "error", "-f", "yuv4mpegpipe", "-i", "pipe:0", "-threads", "1", "-i"];
    private static readonly string[] VIDEO_MAP = ["-map", "0:v:0"];
    private static readonly string[] MP4_OPTIONS = ["-c:v", "libx264", "-threads:v", "1", "-crf", "18",
        "-pix_fmt", "yuv420p", "-vf", "scale=in_range=full:out_range=tv", "-color_range", "tv", "-colorspace", "smpte170m",
        "-c:a", "aac", "-threads:a", "1", "-movflags", "+faststart", "-f", "mp4"];

    public static void Write(WudFileReader disc, string path, Stream destination)
    {
        var temporary = Directory.CreateTempSubdirectory();
        var source = Path.Combine(temporary.FullName, INPUT);
        var output = Path.Combine(temporary.FullName, OUTPUT);
        try
        {
            using (var input = File.Create(source))
                disc.CopyTo(path, input);

            _Encode(source, output);
            using var encoded = File.OpenRead(output);
            encoded.CopyTo(destination);
        }
        finally
        {
            File.Delete(source);
            File.Delete(output);
            temporary.Delete();
        }
    }

    private static void _Encode(string source, string output)
    {
        using var input = File.OpenRead(source);
        var audio = BinkAudioTracks.Options(input);
        using var encoder = _Start(ENCODER, [..INPUT_OPTIONS, source, ..VIDEO_MAP, ..audio, ..MP4_OPTIONS, output], input: true);
        try
        {
            using var decoder = _Start(DECODER, [source], input: false);
            try
            {
                decoder.StandardOutput.BaseStream.CopyTo(encoder.StandardInput.BaseStream);
            }
            finally
            {
                decoder.StandardOutput.Close();
                decoder.WaitForExit();
            }

            if (decoder.ExitCode != SUCCESS)
                throw new InvalidDataException($"Bink 2 decoder exited with code {decoder.ExitCode}.");
        }
        finally
        {
            encoder.StandardInput.Close();
            encoder.WaitForExit();
        }

        if (encoder.ExitCode != SUCCESS)
            throw new InvalidDataException($"FFmpeg exited with code {encoder.ExitCode}.");
    }

    private static Process _Start(string file, string[] arguments, bool input)
    {
        var start = new ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = input, RedirectStandardOutput = !input };
        Array.ForEach(arguments, start.ArgumentList.Add);
        try { return Process.Start(start) ?? throw new IOException($"Could not start {file}."); }
        catch (Win32Exception e) { throw new IOException($"Wii U movie import requires {file} on PATH.", e); }
    }
}
