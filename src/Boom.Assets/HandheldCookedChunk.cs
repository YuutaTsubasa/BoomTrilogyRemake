using System.Buffers.Binary;
using System.Collections;
using System.Text;

namespace Boom.Remake.Assets;

public readonly record struct HandheldCookedChunk(string Tag, ReadOnlyMemory<byte> Payload)
{
    private sealed class Siblings(ReadOnlyMemory<byte> data) : IEnumerable<HandheldCookedChunk>
    {
        public IEnumerator<HandheldCookedChunk> GetEnumerator() => new Cursor(data);
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class Cursor(ReadOnlyMemory<byte> data) : IEnumerator<HandheldCookedChunk>
    {
        private int _offset;
        private HandheldCookedChunk? _current;
        public HandheldCookedChunk Current => _current ?? throw new InvalidOperationException("No current handheld archive chunk.");
        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            _current = null;
            if (_offset == data.Length)
                return false;

            var remaining = data.Span[_offset..];
            if (remaining.Length < HEADER_BYTES)
                throw new InvalidDataException("Incomplete handheld chunk header.");

            var size = BinaryPrimitives.ReadInt32LittleEndian(remaining[TAG_BYTES..]);
            if (size < SIZE_BYTES || size > remaining.Length - TAG_BYTES)
                throw new InvalidDataException($"Invalid handheld chunk length at {_offset}.");

            _current = new(Encoding.ASCII.GetString(remaining[..TAG_BYTES]), data.Slice(_offset + HEADER_BYTES, size - SIZE_BYTES));
            _offset += TAG_BYTES + size;
            return true;
        }

        public void Reset()
        {
            _offset = START;
            _current = null;
        }

        public void Dispose() { }
    }

    private const int TAG_BYTES = 4, SIZE_BYTES = sizeof(int), HEADER_BYTES = TAG_BYTES + SIZE_BYTES;
    private const int START = 0;
    private const string ASSETS = "ASAN", WORLD = "ASWW", FORM = "FORM", DATABASE = "ASDB", PROFILE = "PROF";

    public IEnumerable<HandheldCookedChunk> Children() => Children(Payload);

    public static IEnumerable<HandheldCookedChunk> Children(ReadOnlyMemory<byte> archive) => new Siblings(archive);

    public static IEnumerable<HandheldCookedChunk> Assets(ReadOnlyMemory<byte> archive)
    {
        var root = Children(archive).Single(c => c.Tag is ASSETS or FORM);
        return root.Tag == FORM ? _Profiles(root) : root.Children().Single(c => c.Tag == DATABASE).Children();
    }

    public static IEnumerable<HandheldCookedChunk> World(ReadOnlyMemory<byte> archive)
    {
        var root = Children(archive).Single(c => c.Tag is WORLD or FORM);
        return _Profiles(root.Tag == FORM ? root : root.Children().Single(c => c.Tag == FORM));
    }

    private static IEnumerable<HandheldCookedChunk> _Profiles(HandheldCookedChunk form) =>
        form.Children().Where(c => c.Tag == PROFILE).SelectMany(c => c.Children());
}
