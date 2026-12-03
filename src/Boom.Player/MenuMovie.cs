using SDL;
using Vortice.MediaFoundation;
using static SDL.SDL3;
using static Vortice.MediaFoundation.MediaFactory;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuMovie : IDisposable
{
    private const SourceReaderIndex VIDEO = SourceReaderIndex.FirstVideoStream;
    private const ulong WORD = 0x100000000UL;
    private const int ZERO = 0, HALF = 2, MAX_SIDE = 4096, MAX_PREROLL_SAMPLES = 512;
    private const long SEEK_GAP = TimeSpan.TicksPerSecond;
    private readonly IMFSourceReader _reader;
    private readonly long _duration;
    private long _start, _end;
    public PlayerTexture Texture { get; }

    public MenuMovie(SDL_Renderer* renderer, byte[] clip)
    {
        MFStartup().CheckError();
        try
        {
            _reader = MFCreateSourceReaderFromByteStream(clip);
            using var type = MFCreateMediaType();
            type.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Video);
            type.Set(MediaTypeAttributeKeys.Subtype, VideoFormatGuids.NV12);
            _reader.SetCurrentMediaType(VIDEO, type);
            using var format = _reader.GetCurrentMediaType(VIDEO);
            var size = format.GetUInt64(MediaTypeAttributeKeys.FrameSize);
            var width = checked((int)(size / WORD));
            var height = checked((int)(size % WORD));
            if (width is <= ZERO or > MAX_SIDE || height is <= ZERO or > MAX_SIDE || !int.IsEvenInteger(width) || !int.IsEvenInteger(height))
                throw new InvalidDataException("Unsupported title movie dimensions.");

            _duration = Convert.ToInt64(_reader.GetPresentationAttribute(SourceReaderIndex.MediaSource, PresentationDescriptionAttributeKeys.Duration).Value);
            if (_duration <= ZERO)
                throw new InvalidDataException("Missing title movie duration.");

            Texture = new(renderer, width, height);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public bool Update(TimeSpan clock)
    {
        var target = clock.Ticks % _duration;
        if (target >= _start && target < _end)
            return false;

        if (target < _start || target - _end > SEEK_GAP)
            _reader.SetCurrentPosition(target);
        if (!Enumerable.Range(ZERO, MAX_PREROLL_SAMPLES).Any(_ => _Read(target)))
            throw new InvalidDataException("Title movie did not reach the requested presentation time.");

        return true;
    }

    public int Wait(TimeSpan time, int limit)
    {
        const int MIN_WAIT = 1;
        var at = time.Ticks % _duration;
        var remaining = at < _start ? ZERO : TimeSpan.FromTicks(_end - at).TotalMilliseconds;
        return (int)Math.Clamp(Math.Ceiling(remaining), MIN_WAIT, limit);
    }

    private bool _Read(long target)
    {
        using var sample = _reader.ReadSample(VIDEO, default, out _, out var flags, out var timestamp);
        if (flags.HasFlag(SourceReaderFlag.Error))
            throw new InvalidDataException("Could not decode the title movie.");

        if (sample == null)
        {
            if (!flags.HasFlag(SourceReaderFlag.EndOfStream))
                return false;

            if (_end <= ZERO)
                throw new InvalidDataException("Title movie contains no frames.");

            _end = _duration;
            return true;
        }

        var end = checked(timestamp + sample.SampleDuration);
        if (end <= timestamp)
            throw new InvalidDataException("Invalid title movie frame timing.");

        if (end <= target)
            return false;

        using var buffer = sample.ConvertToContiguousBuffer();
        buffer.Lock(out var pixels, out _, out var length);
        try
        {
            var pitch = Texture.Width;
            var plane = checked(pitch * Texture.Height);
            if (length != plane + plane / HALF)
                throw new InvalidDataException("Unexpected title movie frame size.");

            if (!SDL_UpdateNVTexture(Texture.Handle, null, (byte*)pixels, pitch, (byte*)pixels + plane, pitch))
                throw new IOException(SDL_GetError());
        }
        finally { buffer.Unlock(); }
        _start = timestamp;
        _end = end;
        return true;
    }

    public void Dispose()
    {
        Texture?.Dispose();
        _reader?.Dispose();
        MFShutdown();
    }
}
