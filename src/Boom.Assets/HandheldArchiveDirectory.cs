using System.Buffers.Binary;
using System.Collections;
using System.Text;

namespace Boom.Remake.Assets;

public readonly record struct HandheldChunkRegion(string Tag, long Offset, long Bytes);

public sealed class HandheldArchiveDirectory
{
    private sealed class Siblings(HandheldChunkRegion parent, Func<long, long, HandheldChunkRegion> read) : IEnumerable<HandheldChunkRegion>
    {
        public IEnumerator<HandheldChunkRegion> GetEnumerator() => new Cursor(parent, read);
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class Cursor(HandheldChunkRegion parent, Func<long, long, HandheldChunkRegion> read) : IEnumerator<HandheldChunkRegion>
    {
        private readonly long _end = parent.Offset + parent.Bytes;
        private long _next = parent.Offset;
        private HandheldChunkRegion? _current;
        public HandheldChunkRegion Current => _current ?? throw new InvalidOperationException("No current handheld archive chunk.");
        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            _current = null;
            if (_next == _end)
                return false;

            if (_end - _next < HEADER_BYTES)
                throw new InvalidDataException("Incomplete handheld chunk header.");

            var child = read(_next, _end);
            _next = child.Offset + child.Bytes;
            _current = child;
            return true;
        }

        public void Reset()
        {
            _next = parent.Offset;
            _current = null;
        }

        public void Dispose() { }
    }

    private const int TAG_BYTES = 4, SIZE_BYTES = sizeof(int), HEADER_BYTES = TAG_BYTES + SIZE_BYTES;
    private const int START = 0, MATCH_LIMIT = 2;
    private const string ASSETS = "ASAN", WORLD = "ASWW", FORM = "FORM", DATABASE = "ASDB", PROFILE = "PROF";
    private readonly HandheldChunkRegion _file;
    private readonly Func<long, long, HandheldChunkRegion> _read;

    internal HandheldArchiveDirectory(ReadOnlyMemory<byte> archive)
    {
        _file = new(string.Empty, START, archive.Length);
        _read = (offset, end) => _Decode(archive.Span.Slice((int)offset, HEADER_BYTES), offset, end);
    }

    public HandheldArchiveDirectory(Stream source, long length)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanSeek || !source.CanRead)
            throw new ArgumentException("A handheld archive requires a readable, seekable stream.", nameof(source));

        var start = source.Position;
        if (start < START || length < START || start > source.Length - length)
            throw new InvalidDataException("Handheld archive exceeds its source stream.");

        _file = new(string.Empty, start, length);
        _read = (offset, end) =>
        {
            Span<byte> header = stackalloc byte[HEADER_BYTES];
            source.Position = offset;
            source.ReadExactly(header);
            return _Decode(header, offset, end);
        };
    }

    public IEnumerable<HandheldChunkRegion> Roots() => Children(_file);

    public IEnumerable<HandheldChunkRegion> Children(HandheldChunkRegion parent)
    {
        if (parent.Offset < _file.Offset || parent.Bytes < START || parent.Offset > _file.Offset + _file.Bytes - parent.Bytes)
            throw new InvalidDataException("Handheld chunk lies outside its archive.");

        return new Siblings(parent, _read);
    }

    public HandheldChunkRegion Child(HandheldChunkRegion parent, string tag) =>
        _Single(Children(parent).Where(c => c.Tag == tag), tag);

    public IEnumerable<HandheldChunkRegion> Assets()
    {
        var root = _Single(Roots().Where(c => c.Tag is ASSETS or FORM), ASSETS);
        return root.Tag == FORM ? _Profiles(root) : Children(Child(root, DATABASE));
    }

    public IEnumerable<HandheldChunkRegion> World()
    {
        var root = _Single(Roots().Where(c => c.Tag is WORLD or FORM), WORLD);
        return _Profiles(root.Tag == FORM ? root : Child(root, FORM));
    }

    private IEnumerable<HandheldChunkRegion> _Profiles(HandheldChunkRegion form) =>
        Children(form).Where(c => c.Tag == PROFILE).SelectMany(Children);

    private static HandheldChunkRegion _Single(IEnumerable<HandheldChunkRegion> matches, string tag) =>
        matches.Take(MATCH_LIMIT).ToArray() is [var item] ? item : throw new InvalidDataException($"Expected one {tag} chunk in the handheld archive.");

    private static HandheldChunkRegion _Decode(ReadOnlySpan<byte> header, long offset, long end)
    {
        var size = BinaryPrimitives.ReadInt32LittleEndian(header[TAG_BYTES..]);
        if (size < SIZE_BYTES || size > end - offset - TAG_BYTES)
            throw new InvalidDataException($"Invalid handheld chunk length at {offset}.");

        return new(Encoding.ASCII.GetString(header[..TAG_BYTES]), offset + HEADER_BYTES, size - SIZE_BYTES);
    }
}
