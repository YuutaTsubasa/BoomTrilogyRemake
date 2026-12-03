using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace Boom.Remake.Assets;

public readonly record struct SampleLoop(int Start, int End);

public static class PcmWaveWriter
{
    private const int FORMAT_SIZE = 16, RIFF_OVERHEAD = 36;
    private const int SINGLE_LOOP = 1, EXCLUSIVE_END_OFFSET = 1;
    private const int MIN_CHANNELS = 1, FIRST_FRAME = 0, COMPLETE_FRAME_REMAINDER = 0;
    private const uint NO_SAMPLER_BYTES = 0;
    private const ushort PCM = 1, SAMPLE_BITS = 16;
    private const int SAMPLER_SIZE = 60, CHUNK_HEADER = 8, MIDDLE_C = 60, NANOSECONDS = 1_000_000_000;
    private const int SAMPLE_BYTES = sizeof(short);
    private const int PERIOD = 8, UNITY_NOTE = 12, LOOP_COUNT = 28, LOOP_START = 44, LOOP_END = 48;
    private static readonly byte[] RIFF = "RIFF"u8.ToArray();
    private static readonly byte[] FORMAT = "WAVEfmt "u8.ToArray();
    private static readonly byte[] DATA = "data"u8.ToArray();
    private static readonly byte[] SAMPLER = "smpl"u8.ToArray();

    public static void Write(Stream destination, int sampleRate, int channels, short[] samples, SampleLoop? loop = null)
    {
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        if (channels < MIN_CHANNELS || channels > ushort.MaxValue / SAMPLE_BYTES)
            throw new ArgumentOutOfRangeException(nameof(channels));

        if (samples.Length % channels != COMPLETE_FRAME_REMAINDER)
            throw new ArgumentException("The last PCM frame is incomplete.", nameof(samples));

        if (loop is {} range && (range.Start < FIRST_FRAME || range.End <= range.Start || range.End > samples.Length / channels))
            throw new ArgumentOutOfRangeException(nameof(loop));

        var align = (ushort)(channels * SAMPLE_BYTES);
        var byteRate = checked((uint)((long)sampleRate * align));
        var dataSize = (uint)samples.Length * SAMPLE_BYTES;
        var riffSize = checked(dataSize + RIFF_OVERHEAD + (loop.HasValue ? SAMPLER_SIZE + CHUNK_HEADER : NO_SAMPLER_BYTES));
        using var writer = new BinaryWriter(destination, Encoding.UTF8, leaveOpen: true);
        writer.Write(RIFF);
        writer.Write(riffSize);
        writer.Write(FORMAT);
        writer.Write(FORMAT_SIZE);
        writer.Write(PCM);
        writer.Write((ushort)channels);
        writer.Write(sampleRate);
        writer.Write(byteRate);
        writer.Write(align);
        writer.Write(SAMPLE_BITS);
        writer.Write(DATA);
        writer.Write(dataSize);
        if (BitConverter.IsLittleEndian && samples.Length <= int.MaxValue / SAMPLE_BYTES)
            writer.Write(MemoryMarshal.AsBytes(samples.AsSpan()));
        else
            Array.ForEach(samples, writer.Write);
        if (loop is not {} sampler)
            return;

        _WriteSampler(writer, sampleRate, sampler);
    }

    private static void _WriteSampler(BinaryWriter writer, int sampleRate, SampleLoop loop)
    {
        writer.Write(SAMPLER);
        writer.Write(SAMPLER_SIZE);
        var payload = new byte[SAMPLER_SIZE];
        void Set(int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(offset), value);
        Set(PERIOD, NANOSECONDS / sampleRate);
        Set(UNITY_NOTE, MIDDLE_C);
        Set(LOOP_COUNT, SINGLE_LOOP);
        Set(LOOP_START, loop.Start);
        Set(LOOP_END, loop.End - EXCLUSIVE_END_OFFSET);
        writer.Write(payload);
    }
}
