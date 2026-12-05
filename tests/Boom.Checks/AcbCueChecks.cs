using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Assets;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class AcbCueChecks
{
    private readonly record struct Column(string Name, byte Kind, object Value);
    private const int ZERO = 0, ONE = 1, TWO = 2, BASE = 8, SIZE = 4, ROWS = 10, STRINGS = 12, BLOBS = 16, COLUMNS = 24, COUNT = 28, HEADER = 32;
    private const byte NUMBER = 4, TEXT = 10, BLOB = 11, CONSTANT = 0x30;
    private const string CUE = "OriginalTestCue", NAMES = "CueNameTable", CUES = "CueTable", WAVE = "WaveformTable", SYNTH = "SynthTable", BANK = "AwbFile";
    private const string NAME = "CueName", INDEX = "CueIndex", KIND = "ReferenceType", REF = "ReferenceIndex", LENGTH = "Length", ID = "Id", STREAM = "Streaming", ITEMS = "ReferenceItems";
    private const int WAVE_ID = 27, TIME = 1234, WORD = sizeof(int);
    private static readonly byte[] TAG = "@UTF"u8.ToArray(), AUDIO = [55, 77], TWICE = [0, 1, 0, 0, 0, 1, 0, 0], CYCLE = [0, 2, 0, 0];

    [TestMethod]
    public void ResolvesCaseInsensitiveSynthNamesAndDeduplicatesEmbeddedWaves()
    {
        var cues = new AcbCueSheet(_Sheet(TWICE));
        CollectionAssert.AreEqual(new[] { CUE }, cues.Names.ToArray());
        Assert.AreEqual(TIME, cues.Duration(CUE));
        CollectionAssert.AreEqual(AUDIO, cues.EmbeddedBank.ToArray());
        CollectionAssert.AreEqual(new[] { new AcbWave(WAVE_ID, false) }, cues.Waves(CUE.ToLowerInvariant()).ToArray());
        Assert.IsNull(cues.Duration(string.Empty));
        Assert.ThrowsExactly<InvalidDataException>(() => cues.Waves(string.Empty));
    }

    [TestMethod]
    public void RejectsLoopsTruncationAndOffsetsOutsideTheDeclaredTable()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => new AcbCueSheet(_Sheet(CYCLE)).Waves(CUE));
        Assert.ThrowsExactly<InvalidDataException>(() => new AcbCueSheet(_Sheet(TWICE[..ONE])).Waves(CUE));
        var bytes = _Sheet(TWICE);
        Assert.ThrowsExactly<InvalidDataException>(() => new AcbCueSheet(bytes[..^ONE]));
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(BLOBS), int.MaxValue);
        Assert.ThrowsExactly<InvalidDataException>(() => new AcbCueSheet(bytes));
    }

    private static byte[] _Sheet(byte[] references)
    {
        var names = _Table(new Column(NAME, TEXT, CUE), new(INDEX, NUMBER, ZERO));
        var cues = _Table(new Column(KIND, NUMBER, TWO), new(REF, NUMBER, ZERO), new(LENGTH, NUMBER, TIME));
        var wave = _Table(new Column(ID, NUMBER, WAVE_ID), new(STREAM, NUMBER, ZERO));
        var synth = _Table(new Column(ITEMS, BLOB, references));
        return _Table(new Column(NAMES, BLOB, names), new(CUES, BLOB, cues), new(WAVE, BLOB, wave), new(SYNTH, BLOB, synth), new(BANK, BLOB, AUDIO));
    }

    private static byte[] _Table(params Column[] columns)
    {
        using var schema = new MemoryStream();
        using var strings = new MemoryStream();
        using var blobs = new MemoryStream();
        Array.ForEach(columns, column =>
        {
            schema.WriteByte((byte)(CONSTANT + column.Kind));
            Word(AddString(column.Name));
            if (column.Value is byte[] data)
            {
                Word((int)blobs.Length);
                Word(data.Length);
                blobs.Write(data);
                return;
            }

            Word(column.Value is string text ? AddString(text) : (int)column.Value);
        });
        var rows = checked((int)(HEADER + schema.Length));
        var start = rows + (int)strings.Length;
        byte[] result = [.. new byte[HEADER], .. schema.ToArray(), .. strings.ToArray(), .. blobs.ToArray()];
        TAG.CopyTo(result, ZERO);
        BinaryPrimitives.WriteInt32BigEndian(result.AsSpan(SIZE), result.Length - BASE);
        BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(ROWS), (ushort)(rows - BASE));
        BinaryPrimitives.WriteInt32BigEndian(result.AsSpan(STRINGS), rows - BASE);
        BinaryPrimitives.WriteInt32BigEndian(result.AsSpan(BLOBS), start - BASE);
        BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(COLUMNS), (ushort)columns.Length);
        BinaryPrimitives.WriteInt32BigEndian(result.AsSpan(COUNT), ONE);
        return result;

        int AddString(string value)
        {
            var offset = (int)strings.Length;
            strings.Write(Encoding.UTF8.GetBytes(value));
            strings.WriteByte(ZERO);
            return offset;
        }

        void Word(int value)
        {
            Span<byte> bytes = stackalloc byte[WORD];
            BinaryPrimitives.WriteInt32BigEndian(bytes, value);
            schema.Write(bytes);
        }
    }
}
