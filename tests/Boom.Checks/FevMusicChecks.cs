using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class FevMusicChecks
{
    internal const string EVENT = "Title", BANK = "test";
    private const string TRACK = "A", MUSIC = "music", PATH = "../synthetic/audio/A.ogg", MASTER = "master";
    private const string PROJECT = "PROJ", STRINGS = "STRR", LEGACY = "LGCY", RIFF = "RIFF", FEV = "FEV ", FMT = "FMT ", LIST = "LIST";
    private const int ZERO = 0, ONE = 1, WORD = sizeof(int), ALIGNMENT = 2, PAIR = 8, BANK_SETTINGS = 20, CATEGORY_SETTINGS = 16;
    private const int SIMPLE = 16, EVENT_HEADER = 234, DEFINITION = 172, WAVE_TRAILER = 12, VERSION = 0x00450000;
    private const int LOOP_MODE = 186, LOOP_COUNT = 190, INDEFINITE = -1, TWO = 2, NAME_INDEX = 4;
    private const string OTHER = "SecondEvent";
    private const byte END = 0;

    [TestMethod]
    public void ResolvesAWaveReferenceThroughTheEventAndDeclaredBank()
    {
        var music = new FevMusicProject(Project());
        Assert.AreEqual(BANK, music.Bank);
        Assert.AreEqual(TRACK, music.Sample(EVENT.ToLowerInvariant()));
        Assert.ThrowsExactly<InvalidDataException>(() => music.Sample(TRACK));
    }

    [TestMethod]
    [DataRow("../test", SIMPLE, ZERO)]
    [DataRow(BANK, 8, ZERO)]
    [DataRow(BANK, SIMPLE, ONE)]
    public void RejectsInvalidBankEventTypeOrDefinition(string bank, int type, int definition) =>
        Assert.ThrowsExactly<InvalidDataException>(() => new FevMusicProject(Project(bank, type, definition)));

    [TestMethod]
    public void RejectsBrokenChunkBounds()
    {
        var file = Project();
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(WORD), file.Length - PAIR - ONE);
        Assert.ThrowsExactly<InvalidDataException>(() => new FevMusicProject(file));
    }

    [TestMethod]
    public void SameSampleFollowsEachEventInstance()
    {
        var project = new FevEventProject(Project(secondMode: ONE));
        Assert.AreEqual(new FevSoundEvent(BANK, TRACK, PcmEventMode.Repeat), project.Read(EVENT));
        Assert.AreEqual(new FevSoundEvent(BANK, TRACK, PcmEventMode.Once), project.Read(OTHER));
    }

    [TestMethod]
    public void SharedWavePlaysItsTailOnlyForTheOneShotEvent()
    {
        const int RATE = 8000, MONO = 1, FRAMES = 6;
        const short INTRO = 10, LOOP = 20, TAIL = 30;
        var project = new FevEventProject(Project(secondMode: ONE));
        var wave = new PcmWave(RATE, MONO, [INTRO, LOOP, TAIL], new(ONE, TWO));

        var once = PcmPlayback.FromEvent(wave, project.Read(OTHER).Mode);
        CollectionAssert.AreEqual(wave.Samples, once.Next(FRAMES).ToArray());
        Assert.IsTrue(once.Next(FRAMES).IsEmpty);

        var repeating = PcmPlayback.FromEvent(wave, project.Read(EVENT).Mode);
        var output = new short[FRAMES];
        Assert.AreEqual(FRAMES, repeating.Fill(output));
        CollectionAssert.AreEqual(new[] { INTRO, LOOP, LOOP, LOOP, LOOP, LOOP }, output);
    }

    [TestMethod]
    [DataRow(2, INDEFINITE)]
    [DataRow(0, 3)]
    public void UnsupportedReleaseOrFiniteLoopIsReportedWhenRequested(int mode, int count)
    {
        var project = new FevEventProject(Project(mode: mode, loopCount: count));
        Assert.ThrowsExactly<InvalidDataException>(() => project.Read(EVENT));
    }

    internal static byte[] Project(string bank = BANK, int type = SIMPLE, int definition = ZERO, int mode = ZERO, int loopCount = INDEFINITE, int? secondMode = null)
    {
        var body = new byte[EVENT_HEADER];
        BinaryPrimitives.WriteInt32LittleEndian(body, type);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(DEFINITION), checked((ushort)definition));
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(LOOP_MODE), checked((ushort)mode));
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(LOOP_COUNT), loopCount);
        byte[] records = [.. body, .. Name(MUSIC)];
        byte[] strings = [.. Int(ONE), .. Int(ZERO), .. Text(EVENT), END];
        if (secondMode.HasValue)
        {
            var second = body.ToArray();
            BinaryPrimitives.WriteInt32LittleEndian(second.AsSpan(NAME_INDEX), ONE);
            BinaryPrimitives.WriteUInt16LittleEndian(second.AsSpan(LOOP_MODE), checked((ushort)secondMode.Value));
            records = [.. records, .. second, .. Name(MUSIC)];
            strings = [.. Int(TWO), .. Int(ZERO), .. Int(Text(EVENT).Length + ONE), .. Text(EVENT), END, .. Text(OTHER), END];
        }

        byte[] legacy = [
            .. new byte[PAIR], .. Name(EVENT), .. Int(ONE), .. Int(ONE), .. new byte[BANK_SETTINGS], .. Name(bank),
            .. Name(MASTER), .. new byte[CATEGORY_SETTINGS], .. Int(ONE), .. Name(MUSIC), .. new byte[CATEGORY_SETTINGS], .. Int(ZERO),
            .. Int(ONE), .. Int(ZERO), .. Int(ZERO), .. Int(ZERO), .. Int(secondMode.HasValue ? TWO : ONE), .. records,
            .. Int(ZERO), .. Int(ONE), .. new byte[PAIR], .. Int(ONE), .. Int(ZERO), .. Int(ZERO), .. Name(PATH), .. new byte[WAVE_TRAILER]];
        byte[] project = [.. Text(PROJECT), .. Chunk(LEGACY, legacy), .. Chunk(STRINGS, strings)];
        byte[] payload = [.. Text(FEV), .. Chunk(FMT, Int(VERSION)), .. Chunk(LIST, project)];
        return [.. Text(RIFF), .. Int(payload.Length), .. payload];

        static byte[] Chunk(string tag, byte[] data) => [.. Text(tag), .. Int(data.Length), .. data, .. new byte[data.Length % ALIGNMENT]];
        static byte[] Name(string name) => [.. Int(Encoding.UTF8.GetByteCount(name) + ONE), .. Text(name), END];
        static byte[] Text(string value) => Encoding.UTF8.GetBytes(value);
        static byte[] Int(int value)
        {
            var bytes = new byte[WORD];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
            return bytes;
        }
    }
}
