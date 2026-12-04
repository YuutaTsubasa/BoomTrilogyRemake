using System.Globalization;
using System.Runtime.InteropServices;
using Boom.Remake.Assets;

namespace Boom.Remake.Player;

internal sealed class OpeningMovieFile(byte[] bytes) : IDisposable
{
    private const int FIRST = 0, BLOCK = 65536, MAX_AUDIO = 64 * 1024 * 1024, NEXT = 1;
    private const int RATE = 24000, STEREO = 2;
    private const int FRAME_BYTES = sizeof(short) * STEREO;
    private const string MAP = "-map", FIRST_AUDIO = "0:a:0", LANGUAGE = "0:a:m:language:";
    private static readonly string[] AUDIO = ["-vn", "-ar", RATE.ToString(CultureInfo.InvariantCulture), "-ac",
        STEREO.ToString(CultureInfo.InvariantCulture), "-c:a", "pcm_s16le", "-f", "s16le"];
    private readonly LocalMovieFile _file = new(bytes);

    public MoviePipe Video() => _file.Video();

    public PcmWave Audio(string? language = null)
    {
        using var pipe = _file.Decode([MAP, language == null ? FIRST_AUDIO : LANGUAGE + language, ..AUDIO]);
        using var pcm = new MemoryStream();
        var block = new byte[BLOCK];
        Enumerable.InfiniteSequence(FIRST, NEXT).First(_ =>
        {
            var count = pipe.Output.Read(block);
            if (count == FIRST)
                return true;

            if (pcm.Length + count > MAX_AUDIO)
                throw new InvalidDataException("The opening movie audio exceeds the supported duration.");

            pcm.Write(block.AsSpan(FIRST, count));
            return false;
        });
        pipe.Finish();
        if (pcm.Length == FIRST || pcm.Length % FRAME_BYTES != FIRST)
            throw new InvalidDataException("Expected complete stereo audio frames in the opening movie.");

        var samples = MemoryMarshal.Cast<byte, short>(pcm.GetBuffer().AsSpan(FIRST, (int)pcm.Length)).ToArray();
        if (!BitConverter.IsLittleEndian)
            Array.ConvertAll(samples, System.Buffers.Binary.BinaryPrimitives.ReverseEndianness).CopyTo(samples, FIRST);
        return new(RATE, STEREO, samples, null);
    }

    public void Dispose() => _file.Dispose();
}
