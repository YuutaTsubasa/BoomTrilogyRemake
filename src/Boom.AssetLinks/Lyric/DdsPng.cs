using System.Diagnostics.CodeAnalysis;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace Boom.Remake.Assets.Lyric;

internal static class DdsPng
{
    private const string FFMPEG = "ffmpeg", LENGTH = "{size}";
    private const int SUCCESS = 0;
    private static readonly string[] OPTIONS = ["-hide_banner", "-loglevel", "error", "-nostdin", "-threads", "1", "-f", "dds_pipe",
        "-frame_size", LENGTH, "-i", "pipe:0", "-frames:v", "1", "-threads:v", "1", "-vf", "setsar=1", "-c:v", "png", "-f", "image2pipe", "pipe:1"];

    public static ReadOnlyMemory<byte> Convert(LyricDiffuseImage image)
    {
        var options = new ProcessStartInfo(FFMPEG) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true };
        Array.ForEach(OPTIONS, a => options.ArgumentList.Add(a == LENGTH ? image.Bytes.Length.ToString(CultureInfo.InvariantCulture) : a));
        using var encoder = _Start(options);
        var feed = _Feed(encoder.StandardInput.BaseStream, image.Bytes);
        using var result = new MemoryStream();
        encoder.StandardOutput.BaseStream.CopyTo(result);
        encoder.WaitForExit();
        try { feed.GetAwaiter().GetResult(); }
        catch (IOException error) when (encoder.ExitCode != SUCCESS) { throw new InvalidDataException($"Cannot convert {image.Name} to PNG.", error); }

        if (encoder.ExitCode != SUCCESS || result.Length == SUCCESS)
            throw new InvalidDataException($"Cannot convert {image.Name} to PNG.");

        return result.ToArray();
    }

    private static Process _Start(ProcessStartInfo options)
    {
        try { return Process.Start(options) ?? throw new IOException("Cannot start FFmpeg for the GLB texture conversion."); }
        catch (Win32Exception error) { throw new IOException("Install FFmpeg on PATH to bake the portable PNG textures in a Wii U hero GLB.", error); }
    }

    [SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP007", Justification = "Closing FFmpeg's standard input after the last byte is how it sees the end of the DDS; the Process still owns the stream and tolerates the early close.")]
    private static async Task _Feed(Stream input, ReadOnlyMemory<byte> source)
    {
        using (input)
            await input.WriteAsync(source);
    }
}
