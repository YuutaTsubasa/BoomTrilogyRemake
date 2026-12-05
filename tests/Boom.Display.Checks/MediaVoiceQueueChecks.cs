using Boom.Remake.Assets;
using Boom.Remake.Player;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SDL;
using static SDL.SDL3;

namespace Boom.Display.Checks;

[TestClass]
public sealed unsafe class MediaVoiceQueueChecks
{
    private sealed class Converter : IDisposable
    {
        public SDL_AudioStream* Stream { get; }

        public Converter()
        {
            var format = BitConverter.IsLittleEndian ? SDL_AudioFormat.SDL_AUDIO_S16LE : SDL_AudioFormat.SDL_AUDIO_S16BE;
            var source = new SDL_AudioSpec { freq = SOURCE_RATE, channels = MONO, format = format };
            var output = source;
            output.freq = OUTPUT_RATE;
            Stream = SDL_CreateAudioStream(&source, &output);
            Assert.IsTrue(Stream != null, SDL_GetError());
        }

        public void Put(short[] data)
        {
            if (data.Length == EMPTY)
                return;

            fixed (short* samples = data)
                Assert.IsTrue(SDL_PutAudioStreamData(Stream, (nint)samples, data.Length * SAMPLE_BYTES));
        }

        public byte[] Read()
        {
            var bytes = new byte[SDL_GetAudioStreamAvailable(Stream)];
            if (bytes.Length == EMPTY)
                return bytes;

            fixed (byte* buffer = bytes)
                Assert.AreEqual(bytes.Length, SDL_GetAudioStreamData(Stream, (nint)buffer, bytes.Length));
            return bytes;
        }

        public void Dispose() => SDL_DestroyAudioStream(Stream);
    }

    private const int SOURCE_RATE = 8000, OUTPUT_RATE = 48000, MONO = 1, CHUNK = 2000, SAMPLE_BYTES = sizeof(short);
    private const int EMPTY = 0, ONE_FRAME = 1, SHORT_CLIP = 257, LOOP_END = 2;
    private const int TWO_CHUNKS = CHUNK + CHUNK, CHUNK_PLUS_ONE = CHUNK + ONE_FRAME;
    private const short PEAK = 10000;

    [TestMethod]
    [DataRow(EMPTY)]
    [DataRow(ONE_FRAME)]
    [DataRow(SHORT_CLIP)]
    [DataRow(CHUNK)]
    [DataRow(CHUNK_PLUS_ONE)]
    [DataRow(TWO_CHUNKS)]
    public void LastSubmissionMakesAllResampledFramesReadable(int frames)
    {
        var samples = Enumerable.Range(EMPTY, frames).Select(i => (short)(PEAK - i)).ToArray();
        var queue = new MediaVoiceQueue(new(SOURCE_RATE, MONO, samples, null), PcmEventMode.Once);
        using var actual = new Converter();
        using var expected = new Converter();
        expected.Put(samples);
        Assert.IsTrue(SDL_FlushAudioStream(expected.Stream));
        var chunks = Math.Max(ONE_FRAME, (frames + CHUNK - ONE_FRAME) / CHUNK);
        Array.ForEach(Enumerable.Range(EMPTY, chunks).ToArray(), _ =>
        {
            Assert.IsFalse(queue.Flushed);
            queue.Submit(actual.Stream);
        });
        var reference = expected.Read();
        Assert.AreEqual(frames * (OUTPUT_RATE / SOURCE_RATE) * SAMPLE_BYTES, reference.Length);
        CollectionAssert.AreEqual(reference, actual.Read());
        Assert.IsTrue(queue.Flushed);
        queue.Submit(actual.Stream);
        Assert.IsEmpty(actual.Read());
        Assert.AreEqual((long)frames, queue.QueuedFrames);
    }

    [TestMethod]
    public void RepeatingAudioKeepsTheConverterContinuousAcrossSubmissions()
    {
        short[] samples = [PEAK, -PEAK, PEAK];
        var queue = new MediaVoiceQueue(new(SOURCE_RATE, MONO, samples, new(ONE_FRAME, LOOP_END)), PcmEventMode.Repeat);
        using var actual = new Converter();
        using var expected = new Converter();
        var reference = Enumerable.Repeat((short)-PEAK, CHUNK).ToArray();
        reference[EMPTY] = PEAK;
        queue.Submit(actual.Stream);
        expected.Put(reference);
        CollectionAssert.AreEqual(expected.Read(), actual.Read());
        reference[EMPTY] = -PEAK;
        queue.Submit(actual.Stream);
        expected.Put(reference);
        CollectionAssert.AreEqual(expected.Read(), actual.Read());
        Assert.IsFalse(queue.Flushed);
        Assert.AreEqual((long)TWO_CHUNKS, queue.QueuedFrames);
    }
}
