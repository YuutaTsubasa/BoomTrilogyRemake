using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Security.Cryptography;

namespace Boom.Remake.Assets.WiiU;

public sealed partial class WudFileReader : IDisposable
{
    private const byte RAW = 0, RAW_STREAM = 1;
    private const int START = 0, BLOCK = 16, ROUND_UP = BLOCK - 1, CHUNK = 128 * 1024, CHUNK_ROUND_UP = CHUNK - 1;
    private readonly Stream _image;
    private readonly long _partitionStart, _partitionLength;
    private readonly FrozenDictionary<string, WudFile> _files;
    private readonly Aes _cipher;
    private bool _disposed;
    public WudFileTable Table { get; }

    public WudFileReader(Stream image, WudPartition partition, long partitionEnd, ReadOnlySpan<byte> key)
    {
        ArgumentNullException.ThrowIfNull(partition);
        Table = partition.ReadFileTable(image, partitionEnd, key);
        _image = image;
        _partitionStart = partition.Offset;
        _partitionLength = partitionEnd - partition.Offset;
        if (Table.Files.DistinctBy(file => file.Path, StringComparer.Ordinal).Count() != Table.Files.Count)
            throw new InvalidDataException("Duplicate file path in Wii U partition.");

        _files = Table.Files.ToFrozenDictionary(file => file.Path, StringComparer.Ordinal);
        _cipher = Aes.Create();
        _cipher.SetKey(key);
    }

    public void CopyTo(string path, Stream destination) => _Copy(path, destination, null);

    public byte[] ReadPrefix(string path, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        using var output = new MemoryStream();
        _Copy(path, output, length);
        return output.ToArray();
    }

    private void _Copy(string path, Stream destination, int? prefix)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
            throw new ArgumentException("Expected a writable destination.", nameof(destination));

        if (!_files.TryGetValue(path, out var file))
            throw new FileNotFoundException($"File missing from Wii U partition: {path}", path);

        var section = Table.Sections[file.Section];
        if (file.Offset > section.Length - file.Length || section.Offset > _partitionLength)
            throw new InvalidDataException($"File exceeds its Wii U section: {path}");

        if (section.HashType is not (RAW or RAW_STREAM or INTERLEAVED))
            throw new InvalidDataException($"Unsupported Wii U section hash mode {section.HashType}.");

        if (prefix is { } length)
        {
            if ((uint)length > file.Length)
                throw new EndOfStreamException($"Truncated Wii U file header: {path}");

            file = file with { Length = (uint)length };
        }

        if (file.Length == START)
            return;

        var physicalEnd = Table.Sections.Where(s => s.Offset > section.Offset)
            .Select(s => s.Offset).Append(_partitionLength).Min();
        var available = physicalEnd - section.Offset;
        if (section.HashType == INTERLEAVED)
        {
            _CopyInterleaved(_partitionStart + section.Offset, available, file, destination);
            return;
        }

        var aligned = file.Offset / BLOCK * BLOCK;
        var end = (file.Offset + file.Length + ROUND_UP) / BLOCK * BLOCK;
        if (end > available)
            throw new InvalidDataException($"Encrypted file exceeds its Wii U section: {path}");

        _CopyLinear(_partitionStart + section.Offset, file, aligned, end, destination);
    }

    private void _CopyLinear(long start, WudFile file, long aligned, long end, Stream destination)
    {
        var iv = new byte[BLOCK];
        if (aligned == START)
        {
            BinaryPrimitives.WriteUInt16BigEndian(iv, file.Section);
            _image.Position = start;
        }
        else
        {
            _image.Position = start + aligned - BLOCK;
            _image.ReadExactly(iv);
        }
        var remaining = end - aligned;
        var bufferSize = (int)Math.Min(remaining, CHUNK);
        var encrypted = new byte[bufferSize];
        var plain = new byte[bufferSize];
        var chunks = checked((int)((remaining + CHUNK_ROUND_UP) / CHUNK));
        Enumerable.Range(START, chunks).Aggregate(aligned, (position, _) =>
        {
            var size = (int)Math.Min(end - position, CHUNK);
            var block = encrypted.AsSpan(START, size);
            _image.ReadExactly(block);
            _cipher.DecryptCbc(block, iv, plain, PaddingMode.None);
            block[^BLOCK..].CopyTo(iv);
            var skip = (int)Math.Max(file.Offset - position, START);
            var count = (int)Math.Min(size - skip, file.Offset + file.Length - position - skip);
            destination.Write(plain.AsSpan(skip, count));
            return position + size;
        });
    }

    public void Dispose()
    {
        _disposed = true;
        _cipher.Dispose();
    }
}
