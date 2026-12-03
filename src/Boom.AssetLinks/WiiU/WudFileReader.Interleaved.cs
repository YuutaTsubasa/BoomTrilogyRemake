using System.Security.Cryptography;

namespace Boom.Remake.Assets.WiiU;

public sealed partial class WudFileReader
{
    private const byte INTERLEAVED = 2;
    private const int SECTOR_PAIR = 0x10000, HASHES = 0x400, CONTENT = SECTOR_PAIR - HASHES;
    private const int H0_PER_GROUP = 16, H0_BYTES = SHA1.HashSizeInBytes, LAST_BYTE = 1, NEXT_BLOCK = 1;

    private void _CopyInterleaved(long sectionStart, long available, WudFile file, Stream output)
    {
        var end = file.Offset + file.Length;
        var firstBlock = file.Offset / CONTENT;
        var lastBlock = (end - LAST_BYTE) / CONTENT;
        if (lastBlock >= available / SECTOR_PAIR)
            throw new InvalidDataException($"Interleaved file exceeds its Wii U section: {file.Path}");

        var raw = new byte[SECTOR_PAIR];
        var clear = new byte[SECTOR_PAIR];
        var zeroIv = new byte[BLOCK];
        _image.Position = sectionStart + firstBlock * SECTOR_PAIR;
        var count = checked((int)(lastBlock - firstBlock + NEXT_BLOCK));
        Enumerable.Range(START, count).Aggregate(firstBlock, (index, _) =>
        {
            _image.ReadExactly(raw);
            var hashes = clear.AsSpan(START, HASHES);
            var content = clear.AsSpan(HASHES);
            _cipher.DecryptCbc(raw.AsSpan(START, HASHES), zeroIv, hashes, PaddingMode.None);
            var h0 = hashes.Slice((int)(index % H0_PER_GROUP) * H0_BYTES, H0_BYTES);
            _cipher.DecryptCbc(raw.AsSpan(HASHES), h0[..BLOCK], content, PaddingMode.None);
            Span<byte> digest = stackalloc byte[H0_BYTES];
            SHA1.HashData(content, digest);
            if (!digest.SequenceEqual(h0))
                throw new InvalidDataException($"Wii U content hash mismatch for {file.Path} at block {index}.");

            var logicalStart = index * CONTENT;
            var skip = (int)Math.Max(file.Offset - logicalStart, START);
            var bytes = (int)Math.Min(CONTENT - skip, end - logicalStart - skip);
            output.Write(content.Slice(skip, bytes));
            return index + NEXT_BLOCK;
        });
    }
}
