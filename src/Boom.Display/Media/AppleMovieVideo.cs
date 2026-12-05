using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace Boom.Remake.Display.Media;

public sealed unsafe class AppleMovieVideo : IDisposable
{
    [SuppressMessage("Style", "YTS0014", Justification = "Forward-only YUV4MPEG2 read stream; seek and write Stream overrides unconditionally throw NotSupportedException.")]
    private sealed class AppleY4mStream(AppleMovieVideo owner, byte[] initial) : Stream
    {
        private byte[]? _current = initial;
        private int _position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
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
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private const int ZERO = 0, ONE = 1, PAIR = 2, TWO_PLANES = 2, FAILED_STATUS = 3;
    private const int Y_PLANE = 0, UV_PLANE = 1;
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
    private readonly int[] _lumaRows;
    private readonly int[] _chromaRows;
    private readonly int[] _chromaCols;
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
                _lumaRows = Enumerable.Range(ZERO, _height).ToArray();
                _chromaRows = Enumerable.Range(ZERO, _chromaHeight).ToArray();
                _chromaCols = Enumerable.Range(ZERO, _chromaWidth).ToArray();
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

    private string _FailureDetail()
    {
        var error = AppleObjc.Send(_reader, AppleObjc.Sel(SEL_ERROR));
        var description = error == nint.Zero ? null : AppleObjc.Utf8(AppleObjc.Send(error, AppleObjc.Sel(SEL_DESC)));
        return string.IsNullOrWhiteSpace(description) ? UNKNOWN_ERROR : description;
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
            if (width != _width || height != _height || (int)AppleObjc.BufferPlaneCount(image) < TWO_PLANES)
                throw new InvalidDataException("Unexpected AVFoundation NV12 pixel buffer layout.");

            var buffer = new byte[checked(FRAME_TAG.Length + _lumaBytes + PAIR * _chromaBytes)];
            FRAME_TAG.CopyTo(buffer, ZERO);
            _CopyLuma(image, buffer, FRAME_TAG.Length);
            _DeinterleaveChroma(image, buffer, FRAME_TAG.Length + _lumaBytes, FRAME_TAG.Length + _lumaBytes + _chromaBytes);
            return buffer;
        }
        finally { _ = AppleObjc.UnlockBuffer(image, LOCK_READ_ONLY); }
    }

    private void _CopyLuma(nint image, byte[] destination, int offset)
    {
        var source = AppleObjc.PlaneBase(image, Y_PLANE);
        var stride = checked((int)AppleObjc.PlaneBytesPerRow(image, Y_PLANE));
        if (source == nint.Zero || stride < _width)
            throw new InvalidDataException("Invalid AVFoundation luma plane stride.");

        Array.ForEach(_lumaRows, row =>
            new ReadOnlySpan<byte>((void*)(source + (nint)row * stride), _width)
                .CopyTo(destination.AsSpan(offset + row * _width, _width)));
    }

    private void _DeinterleaveChroma(nint image, byte[] destination, int uOffset, int vOffset)
    {
        var source = AppleObjc.PlaneBase(image, UV_PLANE);
        var stride = checked((int)AppleObjc.PlaneBytesPerRow(image, UV_PLANE));
        if (source == nint.Zero || stride < _chromaWidth * PAIR)
            throw new InvalidDataException("Invalid AVFoundation chroma plane stride.");

        Array.ForEach(_chromaRows, row =>
            _DeinterleaveRow(source + (nint)row * stride, destination, uOffset + row * _chromaWidth, vOffset + row * _chromaWidth));
    }

    private void _DeinterleaveRow(nint rowPtr, byte[] destination, int uOffset, int vOffset) =>
        Array.ForEach(_chromaCols, col =>
        {
            var pair = (byte*)(rowPtr + col * PAIR);
            destination[uOffset + col] = pair[ZERO];
            destination[vOffset + col] = pair[ONE];
        });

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
