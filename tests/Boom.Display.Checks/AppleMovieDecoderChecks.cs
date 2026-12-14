using Boom.Remake.Assets;
using Boom.Remake.Display.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class AppleMovieDecoderChecks
{
    private const int FIRST = 0, NEXT = 1, EXPECTED_FRAMES = 120, HALF_FRAMES = 60;
    private const int SOURCE_RATE = 48000, SOURCE_FRAMES = 4800, MONO = 1, RATE = 24000, STEREO = 2;
    private const int MAX_AUDIO = 64 * 1024 * 1024, TINY_AUDIO_LIMIT = 16;
    private const double TONE_HZ = 440d, AMPLITUDE = 12000d, TWO_PI = Math.PI * 2d;
    private const string FIXTURES = "Fixtures", PATTERN_MOVIE = "test-pattern.mp4", NOT_APPLE = "AVFoundation movie decoding only runs on macOS and iOS.";
    private const string CORRUPT_EXT = ".mp4", WAV_EXT = ".wav", CORRUPT_BODY = "not a valid mp4 container";

    [TestMethod]
    public void DecodesPatternMovieFramesSeeksAndHandlesSilentAudioViaAvFoundation()
    {
        if (!AppleMovieDecoder.Supported)
            Assert.Inconclusive(NOT_APPLE);

        var fixture = Path.Combine(AppContext.BaseDirectory, FIXTURES, PATTERN_MOVIE);
        double frameSeconds;
        using (var video = AppleMovieDecoder.OpenVideo(fixture))
        {
            var frames = new YuvMovieFrames(video.Output);
            frameSeconds = frames.Seconds;
            Assert.IsTrue(frames.Next());
            var luma = frames.Width * frames.Height;
            var chroma = frames.ChromaWidth * frames.ChromaHeight;
            var pixels = frames.Pixels.Span;
            Assert.IsTrue(pixels[..luma].IndexOfAnyExcept((byte)FIRST) >= FIRST);
            Assert.IsTrue(pixels.Slice(luma, chroma).IndexOfAnyExcept((byte)FIRST) >= FIRST);
            Assert.IsTrue(pixels.Slice(luma + chroma, chroma).IndexOfAnyExcept((byte)FIRST) >= FIRST);
            var count = NEXT + Enumerable.InfiniteSequence(FIRST, NEXT).TakeWhile(_ => frames.Next()).Count();
            video.Finish();
            Assert.AreEqual(EXPECTED_FRAMES, count);
            Assert.IsGreaterThan(FIRST, frames.Width);
            Assert.IsGreaterThan(FIRST, frames.Height);
        }

        using (var sought = AppleMovieDecoder.OpenVideo(fixture, TimeSpan.FromSeconds(frameSeconds * HALF_FRAMES)))
        {
            var frames = new YuvMovieFrames(sought.Output);
            var remaining = Enumerable.InfiniteSequence(FIRST, NEXT).TakeWhile(_ => frames.Next()).Count();
            sought.Finish();
            Assert.IsGreaterThan(FIRST, remaining);
            Assert.IsLessThan(EXPECTED_FRAMES, remaining);
        }

        Assert.IsNull(AppleMovieDecoder.ReadAudio(fixture, RATE, STEREO, MAX_AUDIO));
    }

    [TestMethod]
    public void DecodesAndResamplesAudioTrackViaAvFoundation()
    {
        if (!AppleMovieDecoder.Supported)
            Assert.Inconclusive(NOT_APPLE);

        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + WAV_EXT);
        try
        {
            var source = Enumerable.Range(FIRST, SOURCE_FRAMES)
                .Select(index => (short)(Math.Sin(TWO_PI * TONE_HZ * index / SOURCE_RATE) * AMPLITUDE))
                .ToArray();
            using (var stream = File.Create(path))
                PcmWaveWriter.Write(stream, SOURCE_RATE, MONO, source);

            Assert.IsNull(AppleMovieDecoder.ReadAudio(path, RATE, STEREO, MAX_AUDIO, NEXT));
            var decoded = AppleMovieDecoder.ReadAudio(path, RATE, STEREO, MAX_AUDIO);
            Assert.IsNotNull(decoded);
            var wave = decoded.Value;
            Assert.AreEqual(RATE, wave.SampleRate);
            Assert.AreEqual(STEREO, wave.Channels);
            Assert.IsGreaterThan(FIRST, wave.Samples.Length);
            Assert.AreEqual(FIRST, wave.Samples.Length % STEREO);
            Assert.IsTrue(wave.Samples.Any(sample => sample != FIRST));
            Assert.ThrowsExactly<InvalidDataException>(() => AppleMovieDecoder.ReadAudio(path, RATE, STEREO, TINY_AUDIO_LIMIT));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void RejectsCorruptMp4ViaAvFoundation()
    {
        if (!AppleMovieDecoder.Supported)
            Assert.Inconclusive(NOT_APPLE);

        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + CORRUPT_EXT);
        try
        {
            File.WriteAllText(path, CORRUPT_BODY);
            Assert.ThrowsExactly<InvalidDataException>(() =>
            {
                using var _ = AppleMovieDecoder.OpenVideo(path);
            });
        }
        finally { File.Delete(path); }
    }
}
