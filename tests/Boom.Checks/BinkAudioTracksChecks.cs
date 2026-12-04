using System.Buffers.Binary;
using Boom.Remake.Assets.WiiU;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class BinkAudioTracksChecks
{
    private const int COUNT = 40, FIRST_FLAGS = 90, FIRST_ID = 128, TRACKS = 10, WORD = sizeof(int), LAST = 1, START = 0;
    private const ushort STEREO = 0x2000;
    private static readonly int[] PERMUTED = [10, 1, 2, 3, 4, 6, 7, 8, 9, 0];
    private static readonly byte[] REVISION = "KB2i"u8.ToArray();

    [TestMethod]
    public void ResolvesDialogueAndBackgroundByTrackIdEvenWhenTheDiscChangesTheOrder()
    {
        var header = _Header();
        CollectionAssert.AreEqual(PERMUTED, BinkAudioTracks.ReadStemIds(new MemoryStream(header)));
        header[FIRST_ID] = START;
        Assert.IsEmpty(BinkAudioTracks.ReadStemIds(new MemoryStream(header)));
    }

    [TestMethod]
    public void KeepsOtherLayoutsAsSuppliedAndDetectsTruncatedTrackTables()
    {
        var header = _Header();
        Assert.ThrowsExactly<EndOfStreamException>(() => BinkAudioTracks.ReadStemIds(new MemoryStream(header[..^LAST])));
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(FIRST_FLAGS), STEREO);
        Assert.IsEmpty(BinkAudioTracks.ReadStemIds(new MemoryStream(header)));
        header[COUNT] = LAST;
        Assert.IsEmpty(BinkAudioTracks.ReadStemIds(new MemoryStream(header)));
    }

    private static byte[] _Header()
    {
        var header = new byte[FIRST_ID + TRACKS * WORD];
        REVISION.CopyTo(header, START);
        header[COUNT] = TRACKS;
        Array.ForEach(Enumerable.Range(START, TRACKS).ToArray(), index =>
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(FIRST_ID + WORD * index), PERMUTED[index]));
        return header;
    }
}
