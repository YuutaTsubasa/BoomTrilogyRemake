using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Boom.Remake.Assets.WiiU;

internal static class HcaMusic
{
    private const int SUCCESS = 0, END = -1, SAMPLE_BYTES = sizeof(short);
    private const string FFMPEG = "ffmpeg";
    private static readonly string[] OPTIONS = ["-nostdin", "-v", "error", "-xerror", "-threads", "1", "-f", "hca",
        "-i", "pipe:0", "-vn", "-c:a", "pcm_s16le", "-f", "s16le", "pipe:1"];

    public static PcmWave Decode(ReadOnlyMemory<byte> data)
    {
        var timing = HcaTiming.Read(data.Span);
        var info = new ProcessStartInfo(FFMPEG) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true };
        Array.ForEach(OPTIONS, info.ArgumentList.Add);
        using var decoder = _Start(info);
        var feed = _Feed(decoder.StandardInput.BaseStream, data[..timing.EncodedBytes]);
        try
        {
            var pcm = new short[checked(timing.Frames * timing.Channels)];
            var output = decoder.StandardOutput.BaseStream;
            output.ReadExactly(new byte[timing.Delay * timing.Channels * SAMPLE_BYTES]);
            output.ReadExactly(MemoryMarshal.AsBytes(pcm.AsSpan()));
            output.ReadExactly(new byte[timing.Padding * timing.Channels * SAMPLE_BYTES]);
            if (output.ReadByte() != END)
                throw new InvalidDataException("HCA decoder exceeded the declared number of samples.");

            feed.GetAwaiter().GetResult();
            decoder.WaitForExit();
            if (decoder.ExitCode != SUCCESS)
                throw new InvalidDataException("HCA music decode failed.");

            if (!BitConverter.IsLittleEndian)
                BinaryPrimitives.ReverseEndianness(pcm, pcm);

            return new(timing.Rate, timing.Channels, pcm, timing.Loop);
        }
        finally
        {
            if (!decoder.HasExited)
                decoder.Kill();

            try { feed.GetAwaiter().GetResult(); }
            catch (IOException) when (decoder.HasExited) { }
        }
    }

    private static Process _Start(ProcessStartInfo info)
    {
        try { return Process.Start(info) ?? throw new IOException("Cannot start FFmpeg for HCA import."); }
        catch (Win32Exception error) { throw new IOException("FFmpeg is required to import HCA music.", error); }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP007", Justification = "Closing FFmpeg's standard input after the last byte is how it sees the end of the HCA stream; the Process still owns the stream and tolerates the early close.")]
    private static async Task _Feed(Stream input, ReadOnlyMemory<byte> data)
    {
        using (input)
            await input.WriteAsync(data).ConfigureAwait(false);
    }
}
