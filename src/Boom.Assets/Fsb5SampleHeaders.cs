using System.Buffers.Binary;
using Boom.Remake.IO;

namespace Boom.Remake.Assets;

internal sealed record Fsb5Sample(int Rate, int Frames, int Offset, short[][] Coefficients, SampleLoop? Loop);

internal sealed class Fsb5SampleHeaders(ReadOnlyMemory<byte> data)
{
    private const int MODE_BYTES = sizeof(ulong), WORD = sizeof(uint), CHANNEL_BYTES = sizeof(byte), COEFFICIENT_BYTES = sizeof(short);
    private const int FIRST = 0, NEXT = 1, RATE_BIT = 1, RATE_BITS = 4, CHANNEL_BIT = 5, CHANNEL_BITS = 2;
    private const int OFFSET_BIT = 7, OFFSET_BITS = 27, OFFSET_UNIT = 32, FRAMES_BIT = 34, FRAMES_BITS = 30;
    private const int EXTRA_FLAG = 1, LENGTH_BIT = 1, LENGTH_BITS = 24, TYPE_BIT = 25, TYPE_BITS = 7;
    private const uint CHANNEL_CHUNK = 1, RATE_CHUNK = 2, LOOP_CHUNK = 3, COEFFICIENT_CHUNK = 7;
    private const int CHANNEL_HEADER = 46, COEFFICIENT_COUNT = 16, MONO = 1, STEREO = 2, SURROUND = 6, EIGHT_CHANNELS = 8;
    private const int UNKNOWN_RATE = 0, MAX_RATE = 192000;
    private static readonly int[] CHANNELS = [MONO, STEREO, SURROUND, EIGHT_CHANNELS];
    private static readonly int[] RATES = [4000, 8000, 11000, 11025, 16000, 22050, 24000, 32000, 44100, 48000, 96000];
    private int _cursor;

    public bool Complete => _cursor == data.Length;

    public Fsb5Sample Read()
    {
        var mode = BinaryPrimitives.ReadUInt64LittleEndian(_Take(MODE_BYTES).Span);
        var more = BitHelper.ReadField(mode, FIRST, EXTRA_FLAG) != FIRST;
        var rateId = (int)BitHelper.ReadField(mode, RATE_BIT, RATE_BITS);
        var rate = rateId < RATES.Length ? RATES[rateId] : UNKNOWN_RATE;
        var channels = CHANNELS[BitHelper.ReadField(mode, CHANNEL_BIT, CHANNEL_BITS)];
        var frames = (int)BitHelper.ReadField(mode, FRAMES_BIT, FRAMES_BITS);
        var offset = (long)BitHelper.ReadField(mode, OFFSET_BIT, OFFSET_BITS) * OFFSET_UNIT;
        var predictor = ReadOnlyMemory<byte>.Empty;
        SampleLoop? loop = null;
        if (more)
            ReadFlaggedChunks();

        if (more || channels < MONO || rate <= UNKNOWN_RATE || rate > MAX_RATE || predictor.Length != CHANNEL_HEADER * channels || offset > int.MaxValue)
            throw new InvalidDataException("Invalid DSP ADPCM sample metadata.");

        var coefficients = Enumerable.Range(FIRST, channels).Select(channel => Enumerable.Range(FIRST, COEFFICIENT_COUNT)
            .Select(i => BinaryPrimitives.ReadInt16BigEndian(predictor.Span[(channel * CHANNEL_HEADER + i * COEFFICIENT_BYTES)..])).ToArray()).ToArray();
        return new(rate, frames, (int)offset, coefficients, loop);

        void ReadFlaggedChunks()
        {
            var maximumChunks = (data.Length - _cursor) / WORD;
            Enumerable.Range(FIRST, maximumChunks).All(_ => ReadChunk());
        }

        bool ReadChunk()
        {
            var flags = BinaryPrimitives.ReadUInt32LittleEndian(_Take(WORD).Span);
            var size = (int)BitHelper.ReadField(flags, LENGTH_BIT, LENGTH_BITS);
            var payload = _Take(size);
            switch (BitHelper.ReadField(flags, TYPE_BIT, TYPE_BITS))
            {
                case CHANNEL_CHUNK:
                    _Expect(size, CHANNEL_BYTES);
                    channels = payload.Span[FIRST];
                    break;
                case RATE_CHUNK:
                    _Expect(size, WORD);
                    rate = BinaryPrimitives.ReadInt32LittleEndian(payload.Span);
                    break;
                case LOOP_CHUNK:
                    _Expect(size, WORD + WORD);
                    var start = BinaryPrimitives.ReadInt32LittleEndian(payload.Span);
                    var last = BinaryPrimitives.ReadInt32LittleEndian(payload.Span[WORD..]);
                    if (start < FIRST || last < start || last >= frames)
                        throw new InvalidDataException("FSB5 loop exceeds sample frames.");

                    loop = new(start, last + NEXT);
                    break;
                case COEFFICIENT_CHUNK:
                    predictor = payload;
                    break;
            }
            more = BitHelper.ReadField(flags, FIRST, EXTRA_FLAG) != FIRST;
            return more;
        }
    }

    private ReadOnlyMemory<byte> _Take(int size)
    {
        if (size > data.Length - _cursor)
            throw new InvalidDataException("FSB5 metadata exceeds the sample header area.");

        var bytes = data.Slice(_cursor, size);
        _cursor += size;
        return bytes;
    }

    private static void _Expect(int size, int expected)
    {
        if (size != expected)
            throw new InvalidDataException($"Expected {expected} bytes in an FSB5 metadata chunk.");
    }
}
