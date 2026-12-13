using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Boom.Remake.Assets;

namespace Boom.Remake.Display.Media;

public static unsafe class AppleMovieDecoder
{
    [StructLayout(LayoutKind.Sequential)]
    private struct BlockDescriptor
    {
        public nuint Reserved;
        public nuint Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackLoadBlock
    {
        public nint Isa;
        public int Flags;
        public int Reserved;
        public nint Invoke;
        public nint Descriptor;
        public nint State;
    }

    private sealed class TrackLoadState : IDisposable
    {
        private readonly Lock _sync = new();
        private readonly ManualResetEventSlim _ready = new(false);
        private bool _disposed;

        public nint Tracks { get; private set; }
        public nint Error { get; private set; }

        public bool Wait(TimeSpan timeout) => _ready.Wait(timeout);

        public void Complete(nint tracks, nint error)
        {
            lock (_sync)
            {
                if (_disposed)
                    return;

                Tracks = AppleObjc.Retain(tracks);
                Error = AppleObjc.Retain(error);
                _ready.Set();
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                    return;

                _disposed = true;
                AppleObjc.Release(Tracks);
                AppleObjc.Release(Error);
                Tracks = nint.Zero;
                Error = nint.Zero;
                _ready.Dispose();
            }
        }
    }

    private const int ZERO = 0, ONE = 1, BIT_DEPTH = 16, SAMPLE_BYTES = sizeof(short), TIME_SCALE = 600, FAILED_STATUS = 3;
    private const int TRACK_LOAD_TIMEOUT_SECONDS = 30;
    private const uint PIXEL_FORMAT_NV12 = 0x34323076u, AUDIO_FORMAT_LPCM = 0x6C70636Du;
    private const string MEDIA_VIDEO = "vide", MEDIA_AUDIO = "soun", SPACE = " ";
    private const string CLS_URL = "NSURL", CLS_ASSET = "AVURLAsset", CLS_READER = "AVAssetReader", CLS_OUTPUT = "AVAssetReaderTrackOutput";
    private const string SEL_FILE_URL = "fileURLWithPath:", SEL_ASSET = "assetWithURL:", SEL_LOAD_TRACKS = "loadTracksWithMediaType:completionHandler:";
    private const string SEL_COUNT = "count", SEL_AT = "objectAtIndex:", SEL_FPS = "nominalFrameRate";
    private const string SEL_READER = "assetReaderWithAsset:error:", SEL_OUTPUT = "assetReaderTrackOutputWithTrack:outputSettings:";
    private const string SEL_COPY_DATA = "setAlwaysCopiesSampleData:", SEL_ADD_OUTPUT = "addOutput:";
    private const string SEL_TIME_RANGE = "setTimeRange:", SEL_START = "startReading", SEL_CANCEL = "cancelReading";
    private const string SEL_COPY_NEXT = "copyNextSampleBuffer", SEL_STATUS = "status", SEL_ERROR = "error", SEL_DESC = "localizedDescription";
    private const string KEY_PIXEL_FORMAT = "kCVPixelBufferPixelFormatTypeKey";
    private const string KEY_AUDIO_FORMAT = "AVFormatIDKey", KEY_SAMPLE_RATE = "AVSampleRateKey", KEY_CHANNELS = "AVNumberOfChannelsKey";
    private const string KEY_BIT_DEPTH = "AVLinearPCMBitDepthKey", KEY_IS_FLOAT = "AVLinearPCMIsFloatKey";
    private const string KEY_BIG_ENDIAN = "AVLinearPCMIsBigEndianKey", KEY_NON_INTERLEAVED = "AVLinearPCMIsNonInterleaved";
    private static readonly TimeSpan TRACK_LOAD_TIMEOUT = TimeSpan.FromSeconds(TRACK_LOAD_TIMEOUT_SECONDS);
    private static readonly Lazy<nint> TRACK_DESCRIPTOR = new(_AllocateDescriptor);

    public static bool Supported => OperatingSystem.IsMacOS() || OperatingSystem.IsIOS();

    public static AppleMovieVideo OpenVideo(string path, TimeSpan seek = default)
    {
        if (!Supported)
            throw new PlatformNotSupportedException("AVFoundation movie decoding is only available on macOS and iOS.");

        AppleObjc.EnsureLoaded();
        var pool = AppleObjc.PushPool();
        try
        {
            var (asset, track) = _OpenTrack(path, MEDIA_VIDEO);
            if (track == nint.Zero)
                throw new InvalidDataException("The movie contains no video tracks.");

            try
            {
                var settings = AppleObjc.NsDictionary(
                    [AppleObjc.CvSymbol(KEY_PIXEL_FORMAT)],
                    [AppleObjc.NsNumberUInt(PIXEL_FORMAT_NV12)]);
                var (reader, output) = _StartReader(asset, track, settings, seek);
                var fps = AppleObjc.SendFloat(track, AppleObjc.Sel(SEL_FPS));
                return new(reader, output, fps);
            }
            finally { AppleObjc.Release(track); }
        }
        finally { AppleObjc.PopPool(pool); }
    }

    public static PcmWave? ReadAudio(string path, int sampleRate, int channels, int maxBytes)
        => ReadAudio(path, sampleRate, channels, maxBytes, ZERO);

    public static PcmWave? ReadAudio(string path, int sampleRate, int channels, int maxBytes, int trackIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(trackIndex);
        if (!Supported)
            throw new PlatformNotSupportedException("AVFoundation audio decoding is only available on macOS and iOS.");

        AppleObjc.EnsureLoaded();
        var frameBytes = checked(SAMPLE_BYTES * channels);
        var pool = AppleObjc.PushPool();
        try
        {
            var (asset, track) = _OpenTrack(path, MEDIA_AUDIO, (nuint)trackIndex);
            if (track == nint.Zero)
                return null;

            try
            {
                var settings = _AudioSettings(sampleRate, channels);
                var (reader, output) = _StartReader(asset, track, settings, TimeSpan.Zero);
                try
                {
                    using var pcm = new MemoryStream();
                    _DrainAudio(output, pcm, maxBytes);
                    _VerifyReader(reader);
                    return _BuildWave(pcm, sampleRate, channels, frameBytes);
                }
                finally { AppleObjc.SendVoid(reader, AppleObjc.Sel(SEL_CANCEL)); }
            }
            finally { AppleObjc.Release(track); }
        }
        finally { AppleObjc.PopPool(pool); }
    }

    private static (nint Asset, nint Track) _OpenTrack(string path, string mediaType, nuint index = ZERO)
    {
        var url = AppleObjc.Send(AppleObjc.Class(CLS_URL), AppleObjc.Sel(SEL_FILE_URL), AppleObjc.NsString(path));
        var asset = AppleObjc.Send(AppleObjc.Class(CLS_ASSET), AppleObjc.Sel(SEL_ASSET), url);
        if (asset == nint.Zero)
            throw new InvalidDataException("Could not open movie asset with AVFoundation.");

        using var state = new TrackLoadState();
        var selector = AppleObjc.Sel(SEL_LOAD_TRACKS);
        var type = AppleObjc.NsString(mediaType);
        var block = new TrackLoadBlock
        {
            Isa = AppleObjc.StackBlockIsa,
            Invoke = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&_OnTracksLoaded,
            Descriptor = TRACK_DESCRIPTOR.Value,
            State = GCHandle.ToIntPtr(GCHandle.Alloc(state))
        };
        AppleObjc.SendVoid(asset, selector, type, (nint)(&block));
        if (!state.Wait(TRACK_LOAD_TIMEOUT))
            throw new InvalidDataException("Timed out loading AVFoundation tracks.");

        if (state.Error != nint.Zero)
            throw new InvalidDataException(_DescribeError(state.Error, "Could not load AVFoundation tracks."));

        if (state.Tracks == nint.Zero || index >= AppleObjc.SendUInt(state.Tracks, AppleObjc.Sel(SEL_COUNT)))
            return (asset, nint.Zero);

        var track = AppleObjc.Retain(AppleObjc.SendIndex(state.Tracks, AppleObjc.Sel(SEL_AT), index));
        return (asset, track);
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static void _OnTracksLoaded(nint blockPtr, nint tracks, nint error)
    {
        var handle = GCHandle.FromIntPtr(((TrackLoadBlock*)blockPtr)->State);
        var state = (TrackLoadState)handle.Target!;
        handle.Free();
        state.Complete(tracks, error);
    }

    private static nint _AllocateDescriptor()
    {
        var descriptor = (BlockDescriptor*)NativeMemory.Alloc((nuint)Unsafe.SizeOf<BlockDescriptor>());
        descriptor->Reserved = ZERO;
        descriptor->Size = (nuint)Unsafe.SizeOf<TrackLoadBlock>();
        return (nint)descriptor;
    }

    private static (nint Reader, nint Output) _StartReader(nint asset, nint track, nint settings, TimeSpan seek)
    {
        var error = nint.Zero;
        var reader = AppleObjc.SendOut(AppleObjc.Class(CLS_READER), AppleObjc.Sel(SEL_READER), asset, &error);
        if (reader == nint.Zero)
            throw new InvalidDataException(_DescribeError(error, "Could not create AVAssetReader."));

        var output = AppleObjc.Send(AppleObjc.Class(CLS_OUTPUT), AppleObjc.Sel(SEL_OUTPUT), track, settings);
        if (output == nint.Zero)
            throw new InvalidDataException("Could not create AVAssetReaderTrackOutput.");

        AppleObjc.SendBoolArg(output, AppleObjc.Sel(SEL_COPY_DATA), false);
        AppleObjc.SendVoid(reader, AppleObjc.Sel(SEL_ADD_OUTPUT), output);
        if (seek > TimeSpan.Zero)
        {
            var start = AppleObjc.TimeWithSeconds(seek.TotalSeconds, TIME_SCALE);
            var range = AppleObjc.TimeRangeFrom(start, AppleObjc.PositiveInfinity);
            AppleObjc.SendTimeRange(reader, AppleObjc.Sel(SEL_TIME_RANGE), range);
        }

        if (!AppleObjc.SendBool(reader, AppleObjc.Sel(SEL_START)))
            throw new InvalidDataException(_ReaderError(reader, "Could not start AVAssetReader."));

        return (reader, output);
    }

    private static nint _AudioSettings(int sampleRate, int channels) => AppleObjc.NsDictionary(
        [
            AppleObjc.AvfSymbol(KEY_AUDIO_FORMAT),
            AppleObjc.AvfSymbol(KEY_SAMPLE_RATE),
            AppleObjc.AvfSymbol(KEY_CHANNELS),
            AppleObjc.AvfSymbol(KEY_BIT_DEPTH),
            AppleObjc.AvfSymbol(KEY_IS_FLOAT),
            AppleObjc.AvfSymbol(KEY_BIG_ENDIAN),
            AppleObjc.AvfSymbol(KEY_NON_INTERLEAVED)
        ],
        [
            AppleObjc.NsNumberUInt(AUDIO_FORMAT_LPCM),
            AppleObjc.NsNumberDouble(sampleRate),
            AppleObjc.NsNumberInt(channels),
            AppleObjc.NsNumberInt(BIT_DEPTH),
            AppleObjc.NsNumberBool(false),
            AppleObjc.NsNumberBool(false),
            AppleObjc.NsNumberBool(false)
        ]);

    private static void _DrainAudio(nint output, MemoryStream pcm, int maxBytes) =>
        Enumerable.InfiniteSequence(ZERO, ONE).First(_ =>
        {
            var innerPool = AppleObjc.PushPool();
            try
            {
                var sample = AppleObjc.Send(output, AppleObjc.Sel(SEL_COPY_NEXT));
                if (sample == nint.Zero)
                    return true;

                try { _AppendAudioSample(sample, pcm, maxBytes); }
                finally { AppleObjc.CfRelease(sample); }

                return false;
            }
            finally { AppleObjc.PopPool(innerPool); }
        });

    private static void _AppendAudioSample(nint sample, MemoryStream pcm, int maxBytes)
    {
        var block = AppleObjc.SampleDataBuffer(sample);
        if (block == nint.Zero)
            return;

        var length = checked((int)AppleObjc.BlockLength(block));
        if (length == ZERO)
            return;

        if (pcm.Length + length > maxBytes)
            throw new InvalidDataException("The opening movie audio exceeds the supported duration.");

        var chunk = new byte[length];
        fixed (byte* dst = chunk)
            if (AppleObjc.BlockCopy(block, ZERO, (nuint)length, dst) != ZERO)
                throw new InvalidDataException("Could not copy AVFoundation audio sample bytes.");

        pcm.Write(chunk);
    }

    private static void _VerifyReader(nint reader)
    {
        if (AppleObjc.SendInt(reader, AppleObjc.Sel(SEL_STATUS)) == FAILED_STATUS)
            throw new InvalidDataException(_ReaderError(reader, "AVFoundation audio decoding failed."));
    }

    private static PcmWave _BuildWave(MemoryStream pcm, int sampleRate, int channels, int frameBytes)
    {
        if (pcm.Length == ZERO || pcm.Length % frameBytes != ZERO)
            throw new InvalidDataException("Expected complete audio frames in the opening movie.");

        var samples = MemoryMarshal.Cast<byte, short>(pcm.GetBuffer().AsSpan(ZERO, (int)pcm.Length)).ToArray();
        return new(sampleRate, channels, samples, null);
    }

    private static string _ReaderError(nint reader, string fallback) =>
        _DescribeError(AppleObjc.Send(reader, AppleObjc.Sel(SEL_ERROR)), fallback);

    private static string _DescribeError(nint error, string fallback)
    {
        var description = error == nint.Zero ? null : AppleObjc.Utf8(AppleObjc.Send(error, AppleObjc.Sel(SEL_DESC)));
        return string.IsNullOrWhiteSpace(description) ? fallback : string.Concat(fallback, SPACE, description);
    }
}
