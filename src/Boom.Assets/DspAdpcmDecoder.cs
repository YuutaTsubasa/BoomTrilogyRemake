using Boom.Remake.IO;

namespace Boom.Remake.Assets;

public static class DspAdpcmDecoder
{
    private sealed class Channel(short[] coefficients)
    {
        private int _scale, _first, _second;

        public void Start(byte header)
        {
            var predictor = header / NIBBLE_VALUES * PAIR;
            if (predictor >= coefficients.Length)
                throw new InvalidDataException("DSP frame references a missing predictor.");

            _first = coefficients[predictor];
            _second = coefficients[predictor + NEXT];
            _scale = BitHelper.PowerOfTwo(header % NIBBLE_VALUES);
        }

        public short Decode(int nibble, short recent, short older)
        {
            var delta = nibble >= SIGN_BIT ? nibble - NIBBLE_VALUES : nibble;
            var predicted = (long)_first * recent + (long)_second * older + ROUNDING;
            var sample = delta * _scale + BitHelper.SignedIntegerPart(predicted, FRACTION_BITS);
            return (short)Math.Clamp(sample, short.MinValue, short.MaxValue);
        }
    }

    private const int NO_CHANNELS = 0, FIRST_SAMPLE = 0, HEADER_OFFSET = 0, HIGH_NIBBLE = 0;
    private const int FRAME_BYTES = 8, FRAME_SAMPLES = 14, PAIR = 2, COEFFICIENT_COUNT = 16;
    private const int HEADER_BYTES = 1, NEXT = 1, LAST = 1, SIGN_BIT = 8, NIBBLE_VALUES = 16, FRACTION_BITS = 11, ROUNDING = 1024;
    private const short SILENCE = 0;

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

        var pcm = new short[checked(frames * channels)];
        Array.ForEach(Enumerable.Range(FIRST_SAMPLE, channels).ToArray(), DecodeChannel);
        return pcm;

        void DecodeChannel(int channel)
        {
            var decoder = new Channel(coefficients[channel]);
            Enumerable.Range(FIRST_SAMPLE, frames).Aggregate((Recent: SILENCE, Older: SILENCE), (history, frame) =>
            {
                var sample = frame % FRAME_SAMPLES;
                var block = frame / FRAME_SAMPLES * FRAME_BYTES * channels;
                byte Read(int offset) => data.Span[block + (offset / PAIR * channels + channel) * PAIR + offset % PAIR];
                if (sample == FIRST_SAMPLE)
                    decoder.Start(Read(HEADER_OFFSET));

                var packed = Read(HEADER_BYTES + sample / PAIR);
                var nibble = sample % PAIR == HIGH_NIBBLE ? packed / NIBBLE_VALUES : packed % NIBBLE_VALUES;
                var value = decoder.Decode(nibble, history.Recent, history.Older);
                pcm[frame * channels + channel] = value;
                return (value, history.Recent);
            });
        }
    }
}
