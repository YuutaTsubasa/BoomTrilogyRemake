using System.Diagnostics;
using Boom.Remake.Assets;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class MediaVoice : IDisposable
{
    private sealed class AudioDeviceUnavailable(string? message) : IOException(message);

    private const int QUARTERS_PER_SECOND = 4, MIN_FRAMES = 1, MAX_BUFFER_SAMPLES = 65536, EMPTY = 0, SAMPLE_BYTES = sizeof(short);
    private const nint NO_USER_DATA = 0;
    private readonly PcmPlayback _playback;
    private readonly short[]? _repeatBuffer;
    private readonly int _channels, _chunk, _threshold;
    private readonly SDL_AudioStream* _stream;
    private readonly TimeSpan _devicePeriod;
    private Stopwatch? _draining;
    private bool _flushed, _disposed;

    public long QueuedFrames { get; private set; }

    public static MediaVoice? OpenOptional(PcmWave wave, PcmEventMode mode = PcmEventMode.Once)
    {
        try { return new(wave, mode); }
        catch (AudioDeviceUnavailable error)
        {
            Console.Error.WriteLine(error.Message);
            return null;
        }
    }

    public MediaVoice(PcmWave wave, PcmEventMode mode = PcmEventMode.Once)
    {
        _channels = wave.Channels;
        _chunk = Math.Clamp(wave.SampleRate / QUARTERS_PER_SECOND, MIN_FRAMES, Math.Max(MIN_FRAMES, MAX_BUFFER_SAMPLES / _channels));
        _threshold = (int)Math.Min(int.MaxValue, (long)_chunk * _channels * SAMPLE_BYTES);
        _playback = PcmPlayback.FromEvent(wave, mode);
        if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_AUDIO))
            throw new AudioDeviceUnavailable(SDL_GetError());

        try
        {
            var format = BitConverter.IsLittleEndian ? SDL_AudioFormat.SDL_AUDIO_S16LE : SDL_AudioFormat.SDL_AUDIO_S16BE;
            var spec = new SDL_AudioSpec { format = format, channels = wave.Channels, freq = wave.SampleRate };
            _stream = SDL_OpenAudioDeviceStream(SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, &spec, null, NO_USER_DATA);
            if (_stream == null)
                throw new AudioDeviceUnavailable(SDL_GetError());

            SDL_AudioSpec device;
            int frames;
            if (!SDL_GetAudioDeviceFormat(SDL_GetAudioStreamDevice(_stream), &device, &frames))
                throw new AudioDeviceUnavailable(SDL_GetError());

            _devicePeriod = TimeSpan.FromSeconds((double)frames / device.freq);
            if (mode == PcmEventMode.Repeat)
                _repeatBuffer = new short[checked(_chunk * _channels)];
            _Queue();
            if (!SDL_ResumeAudioStreamDevice(_stream))
                throw new AudioDeviceUnavailable(SDL_GetError());
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public bool Finished()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var queued = SDL_GetAudioStreamQueued(_stream);
        if (queued < EMPTY)
            throw new IOException(SDL_GetError());

        if (!_flushed && queued < _threshold)
            _Queue();
        if (!_flushed || queued != EMPTY)
            return false;

        var available = SDL_GetAudioStreamAvailable(_stream);
        if (available < EMPTY)
            throw new IOException(SDL_GetError());

        if (available != EMPTY)
            return false;

        _draining ??= Stopwatch.StartNew();
        return _draining.Elapsed >= _devicePeriod;
    }

    private void _Queue()
    {
        var next = _repeatBuffer == null ? _playback.Next(_chunk)
            : _repeatBuffer.AsMemory().Slice(EMPTY, _playback.Fill(_repeatBuffer) * _channels);
        if (next.IsEmpty)
        {
            if (!SDL_FlushAudioStream(_stream))
                throw new IOException(SDL_GetError());

            _flushed = true;
            return;
        }

        fixed (short* samples = next.Span)
        {
            if (!SDL_PutAudioStreamData(_stream, (nint)samples, checked(next.Length * SAMPLE_BYTES)))
                throw new IOException(SDL_GetError());
        }
        QueuedFrames += next.Length / _channels;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_stream != null)
            SDL_DestroyAudioStream(_stream);
        SDL_QuitSubSystem(SDL_InitFlags.SDL_INIT_AUDIO);
    }
}
