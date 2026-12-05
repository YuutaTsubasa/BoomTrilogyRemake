using System.Buffers.Binary;

namespace Boom.Remake.Assets;

public readonly record struct HcaTiming(int Rate, int Channels, int Delay, int Frames, int Padding, int EncodedBytes, SampleLoop? Loop)
{
    private const int START = 0, ONE = 1, FORMAT = 8, HEADER_SIZE = 6, CHANNELS = 12, RATE_HIGH = 13, RATE_LOW = 14, BLOCKS = 16;
    private const int DELAY = 20, PADDING = 22, COMPRESSION = 24, BLOCK_SIZE = 28, MIN_BLOCK = 8, SAMPLES = 1024, RADIX = 65536;
    private const int COMP_BYTES = 16, DEC_BYTES = 12, TWO_WORDS = 8, SHORT_CHUNK = 6, LOOP_BYTES = 16, HEAD_SKIP = 12, TAIL_SKIP = 14;
    private const int CRC = 2, LOOP_START = 4, LOOP_END = 8, MAX_CHANNELS = 16, OPTIONAL_FIELDS = 4, SAMPLE_BYTES = sizeof(short);
    private static readonly byte[] MAGIC = "HCA\0"u8.ToArray(), FMT = "fmt\0"u8.ToArray(), COMP = "comp"u8.ToArray(), DEC = "dec\0"u8.ToArray();
    private static readonly byte[] LOOP = "loop"u8.ToArray(), PAD = "pad\0"u8.ToArray(), COMMENT = "comm"u8.ToArray();
    private static readonly byte[] CIPHER = "ciph"u8.ToArray(), ATH = "ath\0"u8.ToArray(), VBR = "vbr\0"u8.ToArray(), VOLUME = "rva\0"u8.ToArray();

    public static HcaTiming Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < COMPRESSION + DEC_BYTES || !data.StartsWith(MAGIC) || !data[FORMAT..].StartsWith(FMT))
            throw new InvalidDataException("Expected a plain HCA music header.");

        var codec = data[COMPRESSION..];
        var metadata = COMPRESSION + _CompressionBytes(codec);
        var header = _Short(data, HEADER_SIZE);
        var size = _Short(data, BLOCK_SIZE);
        var blocks = _Word(data, BLOCKS);
        var channels = data[CHANNELS];
        var rate = data[RATE_HIGH] * RADIX + _Short(data, RATE_LOW);
        var delay = _Short(data, DELAY);
        var padding = _Short(data, PADDING);
        var frames = (long)blocks * SAMPLES - delay - padding;
        if (header > data.Length || header < metadata + CRC || size < MIN_BLOCK || blocks <= START || (long)size * blocks > data.Length - header
            || channels is < ONE or > MAX_CHANNELS || rate == START || frames <= START || frames * channels > Array.MaxLength / SAMPLE_BYTES)
            throw new InvalidDataException("Invalid HCA stream dimensions or payload length.");

        var loop = _Loop(data[metadata..(header - CRC)], delay, (int)frames, OPTIONAL_FIELDS);
        return new(rate, channels, delay, (int)frames, padding, header + size * blocks, loop);
    }

    private static SampleLoop? _Loop(ReadOnlySpan<byte> bytes, int delay, int frames, int remaining)
    {
        if (bytes.IsEmpty || bytes.StartsWith(PAD) || bytes.StartsWith(COMMENT))
            return null;

        if (bytes.StartsWith(LOOP))
        {
            if (bytes.Length < LOOP_BYTES)
                throw new InvalidDataException("Truncated HCA loop.");

            var start = (long)_Word(bytes, LOOP_START) * SAMPLES + _Short(bytes, HEAD_SKIP) - delay;
            var end = (_Word(bytes, LOOP_END) + (long)ONE) * SAMPLES - _Short(bytes, TAIL_SKIP) - delay;
            return start >= START && end <= frames && start < end ? new((int)start, (int)end) : throw new InvalidDataException("Invalid HCA loop range.");
        }

        var length = _ChunkBytes(bytes);
        return remaining > START && bytes.Length >= length ? _Loop(bytes[length..], delay, frames, remaining - ONE)
            : throw new InvalidDataException("Invalid HCA metadata sequence.");
    }

    private static int _CompressionBytes(ReadOnlySpan<byte> codec)
    {
        if (codec.StartsWith(COMP))
            return COMP_BYTES;

        if (!codec.StartsWith(DEC))
            throw new InvalidDataException("Unsupported HCA compression header.");

        return DEC_BYTES;
    }

    private static int _ChunkBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(CIPHER) || bytes.StartsWith(ATH))
            return SHORT_CHUNK;

        if (!bytes.StartsWith(VBR) && !bytes.StartsWith(VOLUME))
            throw new InvalidDataException("Unknown HCA metadata chunk.");

        return TWO_WORDS;
    }

    private static int _Short(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadUInt16BigEndian(data[offset..]);
    private static int _Word(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadInt32BigEndian(data[offset..]);
}
