namespace Boom.Remake.Assets;

public sealed class PcmPlayback
{
    private const int FIRST_FRAME = 0, COMPLETE_FRAME_REMAINDER = 0;
    private readonly PcmWave _wave;
    private readonly int _end;
    private readonly int? _restart;
    private int _position;

    private PcmPlayback(PcmWave wave, bool repeat)
    {
        ArgumentNullException.ThrowIfNull(wave);
        ArgumentNullException.ThrowIfNull(wave.Samples);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(wave.Channels);
        if (wave.Samples.Length % wave.Channels != COMPLETE_FRAME_REMAINDER)
            throw new ArgumentException("The last PCM frame is incomplete.", nameof(wave));

        _wave = wave;
        var frames = wave.Samples.Length / wave.Channels;
        var range = repeat ? wave.Loop : null;
        if (range is {} loop && (loop.Start < FIRST_FRAME || loop.Start >= loop.End || loop.End > frames))
            throw new ArgumentException("The playback loop lies outside the PCM frames.", nameof(wave));

        _end = range?.End ?? frames;
        _restart = repeat ? range?.Start ?? FIRST_FRAME : null;
    }

    public static PcmPlayback PlayOnce(PcmWave wave) => new(wave, false);
    public static PcmPlayback Repeat(PcmWave wave) => new(wave, true);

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
