using Boom.Remake.Assets;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class MediaVoiceQueue
{
    private const int QUARTERS_PER_SECOND = 4, MIN_FRAMES = 1, MAX_BUFFER_SAMPLES = 65536, START = 0, SAMPLE_BYTES = sizeof(short);
    private readonly PcmPlayback _playback;
    private readonly short[]? _repeatBuffer;
    private readonly int _channels, _chunk;

    public int ThresholdBytes => (int)Math.Min(int.MaxValue, (long)_chunk * _channels * SAMPLE_BYTES);
    public long QueuedFrames { get; private set; }
    public bool Flushed { get; private set; }

    public MediaVoiceQueue(PcmWave wave, PcmEventMode mode)
    {
        _playback = PcmPlayback.FromEvent(wave, mode);
        _channels = wave.Channels;
        _chunk = Math.Clamp(wave.SampleRate / QUARTERS_PER_SECOND, MIN_FRAMES, Math.Max(MIN_FRAMES, MAX_BUFFER_SAMPLES / _channels));
        if (mode == PcmEventMode.Repeat)
            _repeatBuffer = new short[checked(_chunk * _channels)];
    }

    public void Submit(SDL_AudioStream* stream)
    {
        if (Flushed)
            return;

        var next = _repeatBuffer == null ? _playback.Next(_chunk)
            : _repeatBuffer.AsMemory().Slice(START, _playback.Fill(_repeatBuffer) * _channels);
        if (!next.IsEmpty)
        {
            fixed (short* samples = next.Span)
            {
                if (!SDL_PutAudioStreamData(stream, (nint)samples, checked(next.Length * SAMPLE_BYTES)))
                    throw new IOException(SDL_GetError());
            }

            QueuedFrames += next.Length / _channels;
        }

        if (!_playback.IsComplete)
            return;

        if (!SDL_FlushAudioStream(stream))
            throw new IOException(SDL_GetError());

        Flushed = true;
    }
}
