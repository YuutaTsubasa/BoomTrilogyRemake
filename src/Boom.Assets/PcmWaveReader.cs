using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Boom.Remake.Assets;

public sealed record class PcmWave(int SampleRate, int Channels, short[] Samples, SampleLoop? Loop);

public static class PcmWaveReader
{
    private const int HEADER = 44, CHUNK_SIZE = 4, WAVE_OFFSET = 8, FORMAT_SIZE_OFFSET = 16, FORMAT_BYTES = 16, PCM_FORMAT = 20;
    private const int CHANNELS = 22, RATE = 24, BYTE_RATE = 28, ALIGN = 32, BITS = 34, DATA_TAG = 36, DATA_SIZE = 40;
    private const int PCM = 1, SAMPLE_BITS = 16, SAMPLE_BYTES = sizeof(short), MIN_CHANNELS = 1, MIN_RATE = 1, FRAME_REMAINDER = 0;
    private const int SAMPLER_HEADER = 8, SAMPLER_SIZE = 60, LOOP_COUNT = 36, EXTRA_BYTES = 40, NO_EXTRA_DATA = 0, TYPE = 48, START = 52, END = 56;
    private const int FRACTION = 60, PLAY_COUNT = 64, SINGLE_LOOP = 1, FORWARD = 0, WHOLE_FRAME = 0, INFINITE = 0, END_OFFSET = 1;
    private static readonly byte[] RIFF = "RIFF"u8.ToArray(), FORMAT = "WAVEfmt "u8.ToArray(), DATA = "data"u8.ToArray(), SAMPLER = "smpl"u8.ToArray();

    public static PcmWave Read(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < HEADER || !bytes.StartsWith(RIFF) || !bytes[WAVE_OFFSET..].StartsWith(FORMAT)
            || !bytes[DATA_TAG..].StartsWith(DATA) || _Word(bytes, CHUNK_SIZE) != bytes.Length - WAVE_OFFSET
            || _Word(bytes, FORMAT_SIZE_OFFSET) != FORMAT_BYTES || _Short(bytes, PCM_FORMAT) != PCM || _Short(bytes, BITS) != SAMPLE_BITS)
            throw new InvalidDataException("Expected a bundled 16-bit PCM WAV header.");

        var channels = _Short(bytes, CHANNELS);
        var rate = BinaryPrimitives.ReadInt32LittleEndian(bytes[RATE..]);
        var align = channels * SAMPLE_BYTES;
        var size = _Word(bytes, DATA_SIZE);
        if (channels < MIN_CHANNELS || rate < MIN_RATE || _Short(bytes, ALIGN) != align || _Word(bytes, BYTE_RATE) != (long)rate * align
            || size > bytes.Length - HEADER || size % align != FRAME_REMAINDER)
            throw new InvalidDataException("Invalid PCM frame size, rate or payload length.");

        var data = bytes.Slice(HEADER, (int)size);
        var loop = _ReadLoop(bytes[(HEADER + data.Length)..], data.Length / align);
        var samples = MemoryMarshal.Cast<byte, short>(data).ToArray();
        if (!BitConverter.IsLittleEndian)
            BinaryPrimitives.ReverseEndianness(samples, samples);

        return new(rate, channels, samples, loop);
    }

    private static SampleLoop? _ReadLoop(ReadOnlySpan<byte> chunk, int frames)
    {
        if (chunk.IsEmpty)
            return null;

        if (chunk.Length != SAMPLER_HEADER + SAMPLER_SIZE || !chunk.StartsWith(SAMPLER) || _Word(chunk, CHUNK_SIZE) != SAMPLER_SIZE
            || _Word(chunk, LOOP_COUNT) != SINGLE_LOOP || _Word(chunk, EXTRA_BYTES) != NO_EXTRA_DATA || _Word(chunk, TYPE) != FORWARD
            || _Word(chunk, FRACTION) != WHOLE_FRAME || _Word(chunk, PLAY_COUNT) != INFINITE)
            throw new InvalidDataException("Expected one forward infinite sampler loop.");

        var start = _Word(chunk, START);
        var end = _Word(chunk, END);
        if (end < start || end >= frames)
            throw new InvalidDataException("Sampler loop lies outside the PCM frames.");

        return new((int)start, (int)end + END_OFFSET);
    }

    private static uint _Word(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes[offset..]);
    private static ushort _Short(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(bytes[offset..]);
}
