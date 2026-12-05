using SDL;
using Vortice.MediaFoundation;
using static SDL.SDL3;
using static Vortice.MediaFoundation.MediaFactory;

namespace Boom.Remake.Player;

internal sealed unsafe class MenuMovie : TitleMovie
{
    private const SourceReaderIndex VIDEO = SourceReaderIndex.FirstVideoStream;
    private const ulong WORD = 0x100000000UL;
    private const int FIRST_SAMPLE = 0, MIN_SIDE = 2, HALF = 2, MAX_SIDE = 4096, MAX_PREROLL_SAMPLES = 512;
    private const long START_TIME = 0;
    private const long SEEK_GAP = TimeSpan.TicksPerSecond;
    private readonly LocalMovieFile _file;
    private readonly IMFSourceReader _reader;
    private readonly long _duration;
    private readonly int _stride;
    private long _start, _end;
    private long? _firstTimestamp;
    private bool _started;
    public PlayerTexture Texture { get; }

    public MenuMovie(SDL_Renderer* renderer, LocalMovieFile file)
    {
        _file = file;
        try
        {
            MFStartup().CheckError();
            _started = true;
            _reader = MFCreateSourceReaderFromURL(file.FilePath, null);
            using var type = MFCreateMediaType();
            type.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Video);
            type.Set(MediaTypeAttributeKeys.Subtype, VideoFormatGuids.NV12);
            _reader.SetCurrentMediaType(VIDEO, type);
            using var format = _reader.GetCurrentMediaType(VIDEO);
            var size = format.GetUInt64(MediaTypeAttributeKeys.FrameSize);
            var width = checked((int)(size / WORD));
            _stride = format.GetUInt32(MediaTypeAttributeKeys.DefaultStride, out var stride).Success ? checked((int)stride) : width;
            var height = checked((int)(size % WORD));
            if (width is < MIN_SIDE or > MAX_SIDE || height is < MIN_SIDE or > MAX_SIDE || !int.IsEvenInteger(width) || !int.IsEvenInteger(height))
                throw new InvalidDataException("Unsupported title movie dimensions.");

            _duration = Convert.ToInt64(_reader.GetPresentationAttribute(SourceReaderIndex.MediaSource, PresentationDescriptionAttributeKeys.Duration).Value);
            if (_duration <= START_TIME)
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
        var first = !_firstTimestamp.HasValue;
        if (first)
            _Present(START_TIME);
        if (target >= _start && target < _end)
            return first;

        if (target < _start || target - _end > SEEK_GAP)
            _reader.SetCurrentPosition(target);
        _Present(target);
        return true;
    }

    public int Wait(TimeSpan time, int limit)
    {
        const int MIN_WAIT = 1;
        var at = time.Ticks % _duration;
        var remaining = at < _start ? START_TIME : TimeSpan.FromTicks(_end - at).TotalMilliseconds;
        return (int)Math.Clamp(Math.Ceiling(remaining), MIN_WAIT, limit);
    }

    private void _Present(long target)
    {
        if (!Enumerable.Range(FIRST_SAMPLE, MAX_PREROLL_SAMPLES).Any(_ => _Read(target)))
            throw new InvalidDataException("Title movie did not reach the requested presentation time.");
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

            if (_end <= START_TIME)
                throw new InvalidDataException("Title movie contains no frames.");

            _end = _duration;
            return true;
        }

        _firstTimestamp ??= timestamp;
        timestamp -= _firstTimestamp.Value;
        var end = checked(timestamp + sample.SampleDuration);
        if (end <= timestamp)
            throw new InvalidDataException("Invalid title movie frame timing.");

        if (end <= target)
            return false;

        using var buffer = sample.ConvertToContiguousBuffer();
        buffer.Lock(out var pixels, out _, out var length);
        try
        {
            var (pitch, plane) = _Layout(length);
            if (!SDL_UpdateNVTexture(Texture.Handle, null, (byte*)pixels, pitch, (byte*)pixels + plane, pitch))
                throw new IOException(SDL_GetError());
        }
        finally { buffer.Unlock(); }

        _start = timestamp;
        _end = end;
        return true;
    }

    private (int Pitch, int ChromaOffset) _Layout(int length)
    {
        const int MACROBLOCK = 16, NEXT_BLOCK = MACROBLOCK - 1;
        var width = Texture.Width;
        var height = Texture.Height;
        var paddedHeight = (height + NEXT_BLOCK) / MACROBLOCK * MACROBLOCK;
        var paddedWidth = (width + NEXT_BLOCK) / MACROBLOCK * MACROBLOCK;
        if (Matches(width, height))
            return (width, width * height);

        if (_stride >= width && Matches(_stride, height))
            return (_stride, _stride * height);

        if (_stride >= width && Matches(_stride, paddedHeight))
            return (_stride, _stride * paddedHeight);

        if (!Matches(paddedWidth, paddedHeight))
            throw new InvalidDataException($"Unexpected NV12 buffer length {length} for a {width}x{height} title frame.");

        return (paddedWidth, paddedWidth * paddedHeight);

        bool Matches(int pitch, int rows)
        {
            var luma = (long)pitch * rows;
            return luma + luma / HALF == length;
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP007", Justification = "MenuAnimation hands over the LocalMovieFile it opened; after that this movie is its only owner.")]
    public void Dispose()
    {
        try
        {
            if (_started)
            {
                _started = false;
                Texture?.Dispose();
                _reader?.Dispose();
                MFShutdown();
            }
        }
        finally { _file.Dispose(); }
    }
}
