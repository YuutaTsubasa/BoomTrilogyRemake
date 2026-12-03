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

    internal static byte[] Project(string bank = BANK, int type = SIMPLE, int definition = ZERO)
    {
        var body = new byte[EVENT_HEADER];
        BinaryPrimitives.WriteInt32LittleEndian(body, type);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(DEFINITION), checked((ushort)definition));
        byte[] legacy = [
            .. new byte[PAIR], .. Name(EVENT), .. Int(ONE), .. Int(ONE), .. new byte[BANK_SETTINGS], .. Name(bank),
            .. Name(MASTER), .. new byte[CATEGORY_SETTINGS], .. Int(ONE), .. Name(MUSIC), .. new byte[CATEGORY_SETTINGS], .. Int(ZERO),
            .. Int(ONE), .. Int(ZERO), .. Int(ZERO), .. Int(ZERO), .. Int(ONE), .. body, .. Name(MUSIC),
            .. Int(ZERO), .. Int(ONE), .. new byte[PAIR], .. Int(ONE), .. Int(ZERO), .. Int(ZERO), .. Name(PATH), .. new byte[WAVE_TRAILER]];
        byte[] strings = [.. Int(ONE), .. Int(ZERO), .. Text(EVENT), END];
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
