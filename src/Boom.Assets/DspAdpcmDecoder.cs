using Boom.Remake.IO;

namespace Boom.Remake.Assets;

public static class DspAdpcmDecoder
{
    private sealed class Channel(short[] coefficients)
    {
        private int _recent, _older, _scale, _first, _second;

        public void Start(byte header)
        {
            var predictor = header / NIBBLE_VALUES * PAIR;
            if (predictor >= coefficients.Length)
                throw new InvalidDataException("DSP frame references a missing predictor.");

            _first = coefficients[predictor];
            _second = coefficients[predictor + NEXT];
            _scale = BitHelper.PowerOfTwo(header % NIBBLE_VALUES);
        }

        public short Decode(int nibble)
        {
            var delta = nibble >= SIGN_BIT ? nibble - NIBBLE_VALUES : nibble;
            var predicted = (long)_first * _recent + (long)_second * _older + ROUNDING;
            var sample = delta * _scale + (int)Math.Floor((double)predicted / FIXED_POINT);
            _older = _recent;
            _recent = Math.Clamp(sample, short.MinValue, short.MaxValue);
            return (short)_recent;
        }
    }

    private const int NO_CHANNELS = 0, FIRST_SAMPLE = 0, HEADER_OFFSET = 0, HIGH_NIBBLE = 0;
    private const int FRAME_BYTES = 8, FRAME_SAMPLES = 14, PAIR = 2, COEFFICIENT_COUNT = 16;
    private const int HEADER_BYTES = 1, NEXT = 1, LAST = 1, SIGN_BIT = 8, NIBBLE_VALUES = 16, FIXED_POINT = 2048, ROUNDING = 1024;

    public static short[] Decode(ReadOnlyMemory<byte> data, int frames, params short[][] coefficients)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frames);
        ArgumentNullException.ThrowIfNull(coefficients);
        if (coefficients.Length == NO_CHANNELS || coefficients.Any(c => c == null || c.Length != COEFFICIENT_COUNT))
            throw new ArgumentException("Supply sixteen predictor coefficients per DSP channel.", nameof(coefficients));

        var channels = coefficients.Length;
        var blocks = ((long)frames + FRAME_SAMPLES - LAST) / FRAME_SAMPLES;
        if (blocks * FRAME_BYTES * channels > data.Length)
            throw new InvalidDataException("Truncated DSP ADPCM frame.");

        var states = Array.ConvertAll(coefficients, c => new Channel(c));
        return Enumerable.Range(FIRST_SAMPLE, checked(frames * channels)).Select(DecodeSample).ToArray();

        short DecodeSample(int output)
        {
            var channel = output % channels;
            var frame = output / channels;
            var sample = frame % FRAME_SAMPLES;
            var block = frame / FRAME_SAMPLES * FRAME_BYTES * channels;
            byte Read(int offset) => data.Span[block + (offset / PAIR * channels + channel) * PAIR + offset % PAIR];
            if (sample == FIRST_SAMPLE)
                states[channel].Start(Read(HEADER_OFFSET));

            var packed = Read(HEADER_BYTES + sample / PAIR);
            return states[channel].Decode(sample % PAIR == HIGH_NIBBLE ? packed / NIBBLE_VALUES : packed % NIBBLE_VALUES);
        }
    }
}
