using System.Security.Cryptography;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Boom.Remake.Assets.WiiU;

namespace Boom.Checks;

public sealed partial class WudFileReaderChecks
{
    private const int HASH_MODE = 2, PHYSICAL = 0x10000, HASH_BYTES = 0x400, DATA_BYTES = PHYSICAL - HASH_BYTES;
    private const int GROUP = 16, LAST_IN_GROUP = GROUP - 1, BLOCKS = GROUP + 1, TAIL = 7, HEAD = 33;

    [TestMethod]
    public void ExtractsAcrossAHashGroupBoundaryAndSkipsItsDigestHeaders()
    {
        var raw = new byte[BLOCKS * PHYSICAL];
        var earlier = _Block(raw, LAST_IN_GROUP);
        var later = _Block(raw, GROUP);
        using var image = _Image(raw, GROUP * DATA_BYTES - TAIL, TAIL + HEAD, raw.Length / SECTOR, HASH_MODE);
        using var reader = new WudFileReader(image, new(VOLUME, FIRST), image.Length, KEY);
        using var output = new MemoryStream();
        reader.CopyTo(PATH, output);
        CollectionAssert.AreEqual(earlier[^TAIL..].Concat(later[..HEAD]).ToArray(), output.ToArray());
    }

    [TestMethod]
    public void RejectsBadContentBeforeWritingThatBlock()
    {
        var raw = new byte[PHYSICAL];
        _Block(raw, FIRST);
        raw[HASH_BYTES]++;
        using var image = _Image(raw, FIRST, HEAD, raw.Length / SECTOR, HASH_MODE);
        using var reader = new WudFileReader(image, new(VOLUME, FIRST), image.Length, KEY);
        using var output = new MemoryStream();
        Assert.ThrowsExactly<InvalidDataException>(() => reader.CopyTo(PATH, output));
        Assert.AreEqual((long)FIRST, output.Length);
    }

    [TestMethod]
    public void HashHeadersConsumePhysicalSpaceButDoNotCountAsFileBytes()
    {
        using var image = _Image(new byte[PHYSICAL], DATA_BYTES - ONE, HEAD, DATA_SECTORS, HASH_MODE);
        using var reader = new WudFileReader(image, new(VOLUME, FIRST), image.Length, KEY);
        Assert.ThrowsExactly<InvalidDataException>(() => reader.CopyTo(PATH, Stream.Null));
    }

    private static byte[] _Block(byte[] output, int index)
    {
        var content = new byte[DATA_BYTES];
        new Random(SEED + index).NextBytes(content);
        var hash = SHA1.HashData(content);
        var header = new byte[HASH_BYTES];
        hash.CopyTo(header, index % GROUP * hash.Length);
        using var aes = Aes.Create();
        aes.SetKey(KEY);
        aes.EncryptCbc(header, new byte[BLOCK], PaddingMode.None).CopyTo(output, index * PHYSICAL);
        aes.EncryptCbc(content, hash[..BLOCK], PaddingMode.None).CopyTo(output, index * PHYSICAL + HASH_BYTES);
        return content;
    }
}
