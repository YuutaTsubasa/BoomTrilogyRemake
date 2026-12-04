using System.Buffers.Binary;
using System.Text;

namespace Boom.Remake.Assets.Handheld;

internal readonly record struct Chunk(string Tag, long Offset, long Bytes);

internal sealed class AsanChunks(Stream source)
{
    private const int HEADER = 8, TAG = 4, SIZE_WORD = sizeof(int), START = 0, MATCH_LIMIT = 2;

    public Chunk Child(Chunk parent, string tag)
    {
        var found = Children(parent).Where(c => c.Tag == tag).Take(MATCH_LIMIT).ToArray();
        return found is [var child] ? child : throw new InvalidDataException($"Expected one {tag} chunk under {parent.Tag}.");
    }

    public IEnumerable<Chunk> Children(Chunk parent)
    {
        if (parent.Bytes < START || parent.Offset > source.Length - parent.Bytes || parent.Bytes / HEADER > int.MaxValue)
            throw new InvalidDataException("ASAN region exceeds the source stream.");

        var next = parent.Offset;
        var limit = parent.Offset + parent.Bytes;
        if (parent.Bytes is > START and < HEADER)
            throw new InvalidDataException("Truncated ASAN chunk header.");

        return Enumerable.Range(START, (int)(parent.Bytes / HEADER)).TakeWhile(_ => next != limit).Select(_ =>
        {
            Span<byte> header = stackalloc byte[HEADER];
            source.Position = next;
            source.ReadExactly(header);
            var size = BinaryPrimitives.ReadInt32LittleEndian(header[TAG..]);
            if (size < SIZE_WORD || size > limit - next - TAG)
                throw new InvalidDataException("ASAN chunk exceeds its containing section.");

            var child = new Chunk(Encoding.ASCII.GetString(header[..TAG]), next + HEADER, size - SIZE_WORD);
            next = child.Offset + child.Bytes;
            if (limit - next is > START and < HEADER)
                throw new InvalidDataException("Truncated trailing ASAN chunk header.");

            return child;
        });
    }
}
