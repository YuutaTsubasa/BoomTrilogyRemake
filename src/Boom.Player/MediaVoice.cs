using System.Diagnostics;
using Boom.Remake.Assets;
using SDL;
using static SDL.SDL3;

namespace Boom.Remake.Player;

internal sealed unsafe class MediaVoice : IDisposable
{
    private sealed class AudioDeviceUnavailable(string? message) : IOException(message);

    private const int EMPTY = 0;
    private const nint NO_USER_DATA = 0;
    private readonly MediaVoiceQueue _queue;
    private readonly SDL_AudioStream* _stream;
    private readonly TimeSpan _devicePeriod;
    private Stopwatch? _draining;
    private bool _disposed;

    public long QueuedFrames => _queue.QueuedFrames;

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
        _queue = new(wave, mode);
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
            _queue.Submit(_stream);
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

        if (!_queue.Flushed && queued < _queue.ThresholdBytes)
        {
            _queue.Submit(_stream);
            return false;
        }

        if (!_queue.Flushed || queued != EMPTY)
            return false;

        var available = SDL_GetAudioStreamAvailable(_stream);
        if (available < EMPTY)
            throw new IOException(SDL_GetError());

        if (available != EMPTY)
            return false;

        _draining ??= Stopwatch.StartNew();
        return _draining.Elapsed >= _devicePeriod;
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
