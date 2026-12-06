using System.Globalization;
using System.Runtime.InteropServices;
using Boom.Remake.Assets;
using Boom.Remake.Display.Media;

namespace Boom.Remake.Player;

internal sealed class OpeningMovieFile : IDisposable
{
    private const int FIRST = 0, BLOCK = 65536, MAX_AUDIO = 64 * 1024 * 1024, NEXT = 1;
    private const int RATE = 24000, STEREO = 2;
    private const int FRAME_BYTES = sizeof(short) * STEREO;
    private static readonly string[] AUDIO = ["-map", "0:a:0", "-vn", "-ar", RATE.ToString(CultureInfo.InvariantCulture), "-ac",
        STEREO.ToString(CultureInfo.InvariantCulture), "-c:a", "pcm_s16le", "-f", "s16le"];
    private readonly LocalMovieFile _file;

    private OpeningMovieFile(LocalMovieFile file) => _file = file;

    public static OpeningMovieFile? TryOpen(LocalBundleReader bundle, string id) =>
        LocalMovieFile.TryOpen(bundle, id) is { } file ? new(file) : null;

    public IMovieSource Video() => _file.Video();

    public PcmWave? Audio()
    {
        using (var input = File.OpenRead(_file.FilePath))
            if (!new MovieTracks(input).HasAudio())
                return null;

        if (AppleMovieDecoder.Supported)
            return AppleMovieDecoder.ReadAudio(_file.FilePath, RATE, STEREO, MAX_AUDIO);

        using var pipe = _file.Decode(AUDIO);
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
