namespace Boom.Remake.Assets;

public static class PcmResampler
{
    private const int ZERO = 0, ONE = 1, STEREO = 2, HALF = 2, SURROUND_5_1 = 6;
    private const int CH_FRONT_LEFT = 0, CH_FRONT_RIGHT = 1, CH_CENTER = 2, CH_SURROUND_LEFT = 4, CH_SURROUND_RIGHT = 5;
    private const double SURROUND_DOWNMIX_GAIN = 0.7071067811865475;

    public static PcmWave Resample(ReadOnlySpan<short> samples, int sourceRate, int sourceChannels, int targetRate, int targetChannels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sourceChannels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(targetChannels);
        if (samples.Length % sourceChannels != ZERO)
            throw new ArgumentException("Input PCM samples must contain complete frames.", nameof(samples));

        if (samples.IsEmpty)
            return new(targetRate, targetChannels, [], null);

        if (sourceRate == targetRate && sourceChannels == targetChannels)
            return new(targetRate, targetChannels, samples.ToArray(), null);

        var inputFrames = samples.Length / sourceChannels;
        var outputFrames = sourceRate == targetRate
            ? inputFrames
            : Math.Max(ONE, (int)Math.Round(inputFrames * (double)targetRate / sourceRate, MidpointRounding.AwayFromZero));
        var output = new short[checked(outputFrames * targetChannels)];
        _FillFrames(samples, inputFrames, sourceRate, sourceChannels, targetRate, targetChannels, ZERO, outputFrames, output);
        return new(targetRate, targetChannels, output, null);
    }

    private static void _FillFrames(
        ReadOnlySpan<short> source,
        int inputFrames,
        int sourceRate,
        int sourceChannels,
        int targetRate,
        int targetChannels,
        int frame,
        int count,
        Span<short> destination)
    {
        if (count <= ZERO)
            return;

        if (count == ONE)
        {
            var position = sourceRate == targetRate ? frame : frame * (double)sourceRate / targetRate;
            var first = Math.Min((int)Math.Floor(position), inputFrames - ONE);
            var second = Math.Min(first + ONE, inputFrames - ONE);
            var fraction = position - first;
            _FillChannels(source, first, second, fraction, sourceChannels, targetChannels, ZERO, targetChannels,
                destination.Slice(frame * targetChannels, targetChannels));
            return;
        }

        var half = count / HALF;
        _FillFrames(source, inputFrames, sourceRate, sourceChannels, targetRate, targetChannels, frame, half, destination);
        _FillFrames(source, inputFrames, sourceRate, sourceChannels, targetRate, targetChannels, frame + half, count - half, destination);
    }

    private static void _FillChannels(
        ReadOnlySpan<short> source,
        int first,
        int second,
        double fraction,
        int sourceChannels,
        int targetChannels,
        int channel,
        int count,
        Span<short> destination)
    {
        if (count <= ZERO)
            return;

        if (count == ONE)
        {
            var a = _ChannelSample(source, first, sourceChannels, channel, targetChannels);
            var b = first == second ? a : _ChannelSample(source, second, sourceChannels, channel, targetChannels);
            var interpolated = first == second ? a : a + (b - a) * fraction;
            destination[channel] = (short)Math.Clamp(Math.Round(interpolated), short.MinValue, short.MaxValue);
            return;
        }

        var half = count / HALF;
        _FillChannels(source, first, second, fraction, sourceChannels, targetChannels, channel, half, destination);
        _FillChannels(source, first, second, fraction, sourceChannels, targetChannels, channel + half, count - half, destination);
    }

    private static double _ChannelSample(ReadOnlySpan<short> source, int frame, int sourceChannels, int channel, int targetChannels)
    {
        var frameOffset = frame * sourceChannels;
        if (sourceChannels == ONE)
            return source[frameOffset];

        if (targetChannels == ONE)
            return _Sum(source.Slice(frameOffset, sourceChannels), ZERO, sourceChannels) / (double)sourceChannels;

        if (sourceChannels == SURROUND_5_1 && targetChannels == STEREO)
            return _DownmixSurround51(source.Slice(frameOffset, SURROUND_5_1), channel);

        return channel < sourceChannels ? source[frameOffset + channel] : ZERO;
    }

    private static double _DownmixSurround51(ReadOnlySpan<short> frame, int channel) => channel == CH_FRONT_LEFT
        ? frame[CH_FRONT_LEFT] + SURROUND_DOWNMIX_GAIN * frame[CH_CENTER] + SURROUND_DOWNMIX_GAIN * frame[CH_SURROUND_LEFT]
        : frame[CH_FRONT_RIGHT] + SURROUND_DOWNMIX_GAIN * frame[CH_CENTER] + SURROUND_DOWNMIX_GAIN * frame[CH_SURROUND_RIGHT];

    private static long _Sum(ReadOnlySpan<short> slice, int index, int count)
    {
        if (count <= ZERO)
            return ZERO;

        if (count == ONE)
            return slice[index];

        var half = count / HALF;
        return _Sum(slice, index, half) + _Sum(slice, index + half, count - half);
    }
}
