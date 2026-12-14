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
    private const string MAP = "-map", AUDIO_STREAM = "0:a:";
    private static readonly string[] AUDIO = ["-vn", "-ar", RATE.ToString(CultureInfo.InvariantCulture), "-ac",
        STEREO.ToString(CultureInfo.InvariantCulture), "-c:a", "pcm_s16le", "-f", "s16le"];
    private readonly LocalMovieFile _file;

    private OpeningMovieFile(LocalMovieFile file) => _file = file;

    public static OpeningMovieFile? TryOpen(LocalBundleReader bundle, string id) =>
        LocalMovieFile.TryOpen(bundle, id) is { } file ? new(file) : null;

    public IMovieSource Video() => _file.Video();

    public PcmWave? Audio(int? audioTrack)
    {
        var index = audioTrack ?? FIRST;
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        using (var input = File.OpenRead(_file.FilePath))
            if (!new MovieTracks(input).HasAudio(index))
                return audioTrack.HasValue ? throw new InvalidDataException($"Missing movie audio track {index}.") : null;

        if (AppleMovieDecoder.Supported)
        {
            var wave = AppleMovieDecoder.ReadAudio(_file.FilePath, RATE, STEREO, MAX_AUDIO, index);
            return wave == null && audioTrack.HasValue ? throw new InvalidDataException($"Cannot decode movie audio track {index}.") : wave;
        }

        using var pipe = _file.Decode([MAP, AUDIO_STREAM + index.ToString(CultureInfo.InvariantCulture), ..AUDIO]);
        using var pcm = new MemoryStream();
        var block = new byte[BLOCK];
        Enumerable.InfiniteSequence(FIRST, NEXT).First(_ =>
        {
            var count = pipe.Output.Read(block);
            if (count == FIRST)
                return true;

            if (pcm.Length + count > MAX_AUDIO)
                throw new InvalidDataException("The movie audio exceeds the supported duration.");

            pcm.Write(block.AsSpan(FIRST, count));
            return false;
        });
        pipe.Finish();
        if (pcm.Length == FIRST || pcm.Length % FRAME_BYTES != FIRST)
            throw new InvalidDataException("Expected complete stereo audio frames in the movie.");

        var samples = MemoryMarshal.Cast<byte, short>(pcm.GetBuffer().AsSpan(FIRST, (int)pcm.Length)).ToArray();
        if (!BitConverter.IsLittleEndian)
            Array.ConvertAll(samples, System.Buffers.Binary.BinaryPrimitives.ReverseEndianness).CopyTo(samples, FIRST);
        return new(RATE, STEREO, samples, null);
    }

    public void Dispose() => _file.Dispose();
}
