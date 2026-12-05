using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Boom.Remake.Assets;

public readonly record struct PcmWave(int SampleRate, int Channels, short[] Samples, SampleLoop? Loop);

public static class PcmWaveReader
{
    private const int CHUNK_SIZE = 4, FORMAT_BYTES = 16, EXTENDED_BYTES = 18, PCM_FORMAT = 0;
    private const int CHANNELS = 2, RATE = 4, BYTE_RATE = 8, ALIGN = 12, BITS = 14;
    private const int PCM = 1, SAMPLE_BITS = 16, SAMPLE_BYTES = sizeof(short), MIN_CHANNELS = 1, MIN_RATE = 1, FRAME_REMAINDER = 0;
    private const int SAMPLER_HEADER = 8, SAMPLER_SIZE = 60, LOOP_COUNT = 36, EXTRA_BYTES = 40, NO_EXTRA_DATA = 0, TYPE = 48, START = 52, END = 56;
    private const int SAMPLER_FIELDS = 36, NO_LOOPS = 0;
    private const int FRACTION = 60, PLAY_COUNT = 64, SINGLE_LOOP = 1, FORWARD = 0, WHOLE_FRAME = 0, INFINITE = 0, END_OFFSET = 1;
    private static readonly byte[] SAMPLER = "smpl"u8.ToArray();

    public static PcmWave Read(byte[] bytes)
    {
        var chunks = new RiffWaveChunks(bytes);
        chunks.TakeRemaining(bytes);
        return _Decode(bytes, chunks);
    }

    public static PcmWave Read(ReadOnlySpan<byte> bytes)
    {
        var chunks = new RiffWaveChunks(bytes);
        if (!chunks.TakeWriterLayout(bytes))
            chunks.TakeRemaining(bytes.ToArray());
        return _Decode(bytes, chunks);
    }

    private static PcmWave _Decode(ReadOnlySpan<byte> bytes, RiffWaveChunks chunks)
    {
        var fmt = bytes[chunks.Format];
        if (fmt.Length is not (FORMAT_BYTES or EXTENDED_BYTES) || fmt.Length == EXTENDED_BYTES && _Short(fmt, FORMAT_BYTES) != NO_EXTRA_DATA
            || _Short(fmt, PCM_FORMAT) != PCM || _Short(fmt, BITS) != SAMPLE_BITS)
            throw new InvalidDataException("Expected a 16-bit PCM WAV format.");

        var channels = _Short(fmt, CHANNELS);
        var rate = BinaryPrimitives.ReadInt32LittleEndian(fmt[RATE..]);
        var align = channels * SAMPLE_BYTES;
        var data = bytes[chunks.Data];
        if (channels < MIN_CHANNELS || rate < MIN_RATE || _Short(fmt, ALIGN) != align || _Word(fmt, BYTE_RATE) != (long)rate * align
            || data.Length % align != FRAME_REMAINDER)
            throw new InvalidDataException("Invalid PCM frame size, rate or payload length.");

        var loop = _ReadLoop(bytes[chunks.Sampler], data.Length / align);
        var samples = MemoryMarshal.Cast<byte, short>(data).ToArray();
        if (!BitConverter.IsLittleEndian)
            BinaryPrimitives.ReverseEndianness(samples, samples);

        return new(rate, channels, samples, loop);
    }

    private static SampleLoop? _ReadLoop(ReadOnlySpan<byte> chunk, int frames)
    {
        if (chunk.IsEmpty)
            return null;

        if (chunk.Length >= SAMPLER_HEADER + SAMPLER_FIELDS && _Word(chunk, LOOP_COUNT) == NO_LOOPS)
        {
            if (_Word(chunk, EXTRA_BYTES) != chunk.Length - SAMPLER_HEADER - SAMPLER_FIELDS)
                throw new InvalidDataException("Invalid WAV sampler data length.");

            return null;
        }

        if (chunk.Length != SAMPLER_HEADER + SAMPLER_SIZE || !chunk.StartsWith(SAMPLER) || !_OneLoop(chunk) || !_Forever(chunk))
            throw new InvalidDataException("Expected one forward infinite sampler loop.");

        var start = _Word(chunk, START);
        var end = _Word(chunk, END);
        if (end < start || end >= frames)
            throw new InvalidDataException("Sampler loop lies outside the PCM frames.");

        return new((int)start, (int)end + END_OFFSET);
    }

    private static bool _OneLoop(ReadOnlySpan<byte> chunk) =>
        _Word(chunk, CHUNK_SIZE) == SAMPLER_SIZE && _Word(chunk, LOOP_COUNT) == SINGLE_LOOP && _Word(chunk, EXTRA_BYTES) == NO_EXTRA_DATA;

    private static bool _Forever(ReadOnlySpan<byte> chunk) =>
        _Word(chunk, TYPE) == FORWARD && _Word(chunk, FRACTION) == WHOLE_FRAME && _Word(chunk, PLAY_COUNT) == INFINITE;

    private static uint _Word(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes[offset..]);
    private static ushort _Short(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(bytes[offset..]);
}
