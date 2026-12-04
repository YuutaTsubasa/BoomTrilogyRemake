namespace Boom.Remake.Assets;

public sealed class PcmPlayback
{
    private enum PlaybackMode { Once, Repeat }
    private const int FIRST_FRAME = 0, COMPLETE_FRAME_REMAINDER = 0, NO_FRAMES = 0;
    private readonly PcmWave _wave;
    private readonly int _end;
    private readonly int? _restart;
    private int _position;

    public bool IsComplete => _position == _end;

    private PcmPlayback(PcmWave wave, PlaybackMode mode)
    {
        ArgumentNullException.ThrowIfNull(wave);
        ArgumentNullException.ThrowIfNull(wave.Samples);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(wave.Channels);
        if (wave.Samples.Length % wave.Channels != COMPLETE_FRAME_REMAINDER)
            throw new ArgumentException("The last PCM frame is incomplete.", nameof(wave));

        _wave = wave;
        var frames = wave.Samples.Length / wave.Channels;
        var range = mode == PlaybackMode.Repeat ? wave.Loop : null;
        if (range is {} loop && (loop.Start < FIRST_FRAME || loop.Start >= loop.End || loop.End > frames))
            throw new ArgumentException("The playback loop lies outside the PCM frames.", nameof(wave));

        _end = range?.End ?? frames;
        _restart = mode == PlaybackMode.Repeat ? range?.Start ?? FIRST_FRAME : null;
    }

    public static PcmPlayback PlayOnce(PcmWave wave) => new(wave, PlaybackMode.Once);
    public static PcmPlayback Repeat(PcmWave wave) => new(wave, PlaybackMode.Repeat);

    public static PcmPlayback FromEvent(PcmWave wave, PcmEventMode mode) => mode switch
    {
        PcmEventMode.Once => PlayOnce(wave), PcmEventMode.Repeat => Repeat(wave),
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    public int Fill(Span<short> destination)
    {
        if (destination.Length % _wave.Channels != COMPLETE_FRAME_REMAINDER || destination.Overlaps(_wave.Samples))
            throw new ArgumentException("Use a separate buffer sized in complete PCM frames.", nameof(destination));

        if (destination.IsEmpty || _end == FIRST_FRAME)
            return NO_FRAMES;

        var requested = destination.Length / _wave.Channels;
        var first = Next(requested).Span;
        first.CopyTo(destination);
        var rest = destination[first.Length..];
        if (rest.IsEmpty || _restart is not int start)
            return first.Length / _wave.Channels;

        var period = _end - start;
        var seed = Math.Min(period * _wave.Channels, rest.Length);
        _wave.Samples.AsSpan(start * _wave.Channels, seed).CopyTo(rest);
        _Extend(rest, seed);
        _position = start + rest.Length / _wave.Channels % period;
        return requested;
    }

    private static void _Extend(Span<short> samples, int filled)
    {
        if (filled == samples.Length)
            return;

        var count = Math.Min(filled, samples.Length - filled);
        samples[..count].CopyTo(samples[filled..]);
        _Extend(samples, filled + count);
    }

    public ReadOnlyMemory<short> Next(int maximumFrames)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumFrames);
        var frames = Math.Min(maximumFrames, _end - _position);
        var samples = _wave.Samples.AsMemory(_position * _wave.Channels, frames * _wave.Channels);
        _position += frames;
        if (_position == _end && _restart is int start)
            _position = start;

        return samples;
    }
}
