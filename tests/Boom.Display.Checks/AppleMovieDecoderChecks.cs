using Boom.Remake.Assets;
using Boom.Remake.Display.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Display.Checks;

[TestClass]
public sealed class AppleMovieDecoderChecks
{
    private const int FIRST = 0, NEXT = 1, EXPECTED_FRAMES = 120, SEEK_SECONDS = 2, RATE = 24000, STEREO = 2, MAX_AUDIO = 64 * 1024 * 1024;
    private const string FIXTURES = "Fixtures", PATTERN_MOVIE = "test-pattern.mp4", NOT_APPLE = "AVFoundation movie decoding only runs on macOS and iOS.";
    private const string CORRUPT_EXT = ".mp4", CORRUPT_BODY = "not a valid mp4 container";

    [TestMethod]
    public void DecodesPatternMovieFramesSeeksAndHandlesSilentAudioViaAvFoundation()
    {
        if (!AppleMovieDecoder.Supported)
            Assert.Inconclusive(NOT_APPLE);

        var fixture = Path.Combine(AppContext.BaseDirectory, FIXTURES, PATTERN_MOVIE);
        using (var video = AppleMovieDecoder.OpenVideo(fixture))
        {
            var frames = new YuvMovieFrames(video.Output);
            var count = Enumerable.InfiniteSequence(FIRST, NEXT).TakeWhile(_ => frames.Next()).Count();
            video.Finish();
            Assert.AreEqual(EXPECTED_FRAMES, count);
            Assert.IsGreaterThan(FIRST, frames.Width);
            Assert.IsGreaterThan(FIRST, frames.Height);
        }

        using (var sought = AppleMovieDecoder.OpenVideo(fixture, TimeSpan.FromSeconds(SEEK_SECONDS)))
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
