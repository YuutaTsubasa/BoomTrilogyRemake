using System.Globalization;
using System.Text;

namespace Boom.Remake.Display.Media;

public sealed unsafe class AppleMovieVideo : IDisposable
{
    private sealed class AppleY4mStream(AppleMovieVideo owner, byte[] initial) : Stream
    {
        private byte[]? _current = initial;
        private int _position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;

        public override long Length => CanSeek ? ZERO : throw new NotSupportedException();

        public override long Position
        {
            get => CanSeek ? _position : throw new NotSupportedException();
            set
            {
                if (!CanSeek)
                    throw new NotSupportedException();

                _position = checked((int)value);
            }
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (buffer.IsEmpty)
                return ZERO;

            if (_current == null || _position >= _current.Length)
            {
                _current = owner.ReadNextFrame();
                _position = ZERO;
                if (_current == null)
                    return ZERO;
            }

            var take = Math.Min(buffer.Length, _current.Length - _position);
            _current.AsSpan(_position, take).CopyTo(buffer);
            _position += take;
            return take;
        }

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) =>
            CanSeek ? offset : throw new NotSupportedException();

        public override void SetLength(long value)
        {
            if (!CanWrite)
                throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (!CanWrite)
                throw new NotSupportedException();
        }
    }

    private const int ZERO = 0, ONE = 1, PAIR = 2, THREE_PLANES = 3, FAILED_STATUS = 3;
    private const int Y_PLANE = 0, U_PLANE = 1, V_PLANE = 2;
    private const int FPS_SCALE = 1000, DEFAULT_FPS = 30;
    private const double MIN_FPS = 1d, MAX_FPS = 120d;
    private const ulong LOCK_READ_ONLY = 1UL;
    private const string HEADER_PREFIX = "YUV4MPEG2 W", HEADER_HEIGHT = " H", HEADER_RATE = " F";
    private const string HEADER_COLON = ":", HEADER_SUFFIX = " C420\n", FRAME_HEADER = "FRAME\n";
    private const string UNKNOWN_ERROR = "unknown error";
    private const string SEL_COPY_NEXT = "copyNextSampleBuffer", SEL_CANCEL = "cancelReading", SEL_STATUS = "status";
    private const string SEL_ERROR = "error", SEL_DESC = "localizedDescription";
    private static readonly byte[] FRAME_TAG = Encoding.ASCII.GetBytes(FRAME_HEADER);
    private readonly nint _reader;
    private readonly nint _output;
    private readonly int _width;
    private readonly int _height;
    private readonly int _chromaWidth;
    private readonly int _chromaHeight;
    private readonly int _lumaBytes;
    private readonly int _chromaBytes;
    private readonly AppleY4mStream _stream;
    private bool _disposed;
    public Stream Output => _stream;

    internal AppleMovieVideo(nint reader, nint output, float nominalFps)
    {
        _reader = AppleObjc.Retain(reader);
        _output = AppleObjc.Retain(output);
        try
        {
            var firstSample = _NextSample();
            if (firstSample == nint.Zero)
                throw new InvalidDataException("The movie contains no video frames.");

            try
            {
                var image = AppleObjc.SampleImageBuffer(firstSample);
                if (image == nint.Zero)
                    throw new InvalidDataException("The movie sample did not contain a video pixel buffer.");

                _width = checked((int)AppleObjc.BufferWidth(image));
                _height = checked((int)AppleObjc.BufferHeight(image));
                _chromaWidth = _width / PAIR + _width % PAIR;
                _chromaHeight = _height / PAIR + _height % PAIR;
                _lumaBytes = checked(_width * _height);
                _chromaBytes = checked(_chromaWidth * _chromaHeight);
                var (fpsNum, fpsDen) = _FrameRate(AppleObjc.SampleDuration(firstSample), nominalFps);
                var header = _FormatHeader(_width, _height, fpsNum, fpsDen);
                var firstFrame = _PackFrame(image);
                var initial = new byte[header.Length + firstFrame.Length];
                header.CopyTo(initial, ZERO);
                firstFrame.CopyTo(initial, header.Length);
                _stream = new(this, initial);
            }
            finally { AppleObjc.CfRelease(firstSample); }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Finish()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var pool = AppleObjc.PushPool();
        try
        {
            if (AppleObjc.SendInt(_reader, AppleObjc.Sel(SEL_STATUS)) == FAILED_STATUS)
                throw new InvalidDataException($"AVFoundation movie decoder failed: {_FailureDetail()}");
        }
        finally { AppleObjc.PopPool(pool); }
    }

    private string _FailureDetail()
    {
        var error = AppleObjc.Send(_reader, AppleObjc.Sel(SEL_ERROR));
        var description = error == nint.Zero ? null : AppleObjc.Utf8(AppleObjc.Send(error, AppleObjc.Sel(SEL_DESC)));
        return string.IsNullOrWhiteSpace(description) ? UNKNOWN_ERROR : description;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _stream?.Dispose();
        var pool = AppleObjc.PushPool();
        try
        {
            if (_reader != nint.Zero)
                AppleObjc.SendVoid(_reader, AppleObjc.Sel(SEL_CANCEL));

            AppleObjc.Release(_output);
            AppleObjc.Release(_reader);
        }
        finally { AppleObjc.PopPool(pool); }
    }

    internal byte[]? ReadNextFrame()
    {
        if (_disposed)
            return null;

        var sample = _NextSample();
        if (sample == nint.Zero)
            return null;

        try
        {
            var image = AppleObjc.SampleImageBuffer(sample);
            if (image == nint.Zero)
                throw new InvalidDataException("The movie sample did not contain a video pixel buffer.");

            return _PackFrame(image);
        }
        finally { AppleObjc.CfRelease(sample); }
    }

    private nint _NextSample()
    {
        var pool = AppleObjc.PushPool();
        try { return AppleObjc.Send(_output, AppleObjc.Sel(SEL_COPY_NEXT)); }
        finally { AppleObjc.PopPool(pool); }
    }

    private byte[] _PackFrame(nint image)
    {
        if (AppleObjc.LockBuffer(image, LOCK_READ_ONLY) != ZERO)
            throw new IOException("Could not lock AVFoundation video pixel buffer.");

        try
        {
            var width = checked((int)AppleObjc.BufferWidth(image));
            var height = checked((int)AppleObjc.BufferHeight(image));
            if (width != _width || height != _height || (int)AppleObjc.BufferPlaneCount(image) < THREE_PLANES)
                throw new InvalidDataException("Unexpected AVFoundation YUV420 pixel buffer layout.");

            var buffer = new byte[checked(FRAME_TAG.Length + _lumaBytes + PAIR * _chromaBytes)];
            FRAME_TAG.CopyTo(buffer, ZERO);
            _CopyPlane(image, Y_PLANE, buffer, FRAME_TAG.Length, _width, _height);
            _CopyPlane(image, U_PLANE, buffer, FRAME_TAG.Length + _lumaBytes, _chromaWidth, _chromaHeight);
            _CopyPlane(image, V_PLANE, buffer, FRAME_TAG.Length + _lumaBytes + _chromaBytes, _chromaWidth, _chromaHeight);
            return buffer;
        }
        finally { _ = AppleObjc.UnlockBuffer(image, LOCK_READ_ONLY); }
    }

    private static void _CopyPlane(nint image, int planeIndex, byte[] destination, int offset, int width, int height)
    {
        var source = AppleObjc.PlaneBase(image, (nuint)planeIndex);
        var stride = checked((int)AppleObjc.PlaneBytesPerRow(image, (nuint)planeIndex));
        if (source == nint.Zero || stride < width)
            throw new InvalidDataException("Invalid AVFoundation video plane stride.");

        Array.ForEach(Enumerable.Range(ZERO, height).ToArray(), row =>
            new ReadOnlySpan<byte>((void*)(source + (nint)row * stride), width)
                .CopyTo(destination.AsSpan(offset + row * width, width)));
    }

    private static byte[] _FormatHeader(int width, int height, int fpsNum, int fpsDen) =>
        Encoding.ASCII.GetBytes(string.Concat(
            HEADER_PREFIX, width.ToString(CultureInfo.InvariantCulture),
            HEADER_HEIGHT, height.ToString(CultureInfo.InvariantCulture),
            HEADER_RATE, fpsNum.ToString(CultureInfo.InvariantCulture),
            HEADER_COLON, fpsDen.ToString(CultureInfo.InvariantCulture),
            HEADER_SUFFIX));

    private static (int Numerator, int Denominator) _FrameRate(CmTime duration, float nominalFps)
    {
        if (duration.Flags.HasFlag(CmTimeFlags.Valid) && duration.Value > ZERO && duration.Timescale > ZERO
            && duration.Value <= int.MaxValue)
        {
            var fps = duration.Timescale / (double)duration.Value;
            if (fps is >= MIN_FPS and <= MAX_FPS)
                return (duration.Timescale, (int)duration.Value);
        }

        if (float.IsFinite(nominalFps) && nominalFps is >= (float)MIN_FPS and <= (float)MAX_FPS)
            return ((int)Math.Round(nominalFps * FPS_SCALE), FPS_SCALE);

        return (DEFAULT_FPS, ONE);
    }
}
