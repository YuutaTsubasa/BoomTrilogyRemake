using System.Buffers.Binary;
using System.Text;
using Boom.Remake.Images;

namespace Boom.Remake.Assets.Handheld;

internal static class AsanTexture
{
    private readonly record struct Chunk(string Tag, long Offset, long Bytes);
    private const int HEADER = 8, TAG = 4, SIZE_WORD = sizeof(int), START = 0, MATCH_LIMIT = 2;
    private const int NAME_OFFSET = 12, NAME_BYTES = 32;
    private const byte TERMINATOR = 0;
    private const string ASAN = "ASAN", DATABASE = "ASDB", TEXTURE = "TEXR", INFO = "TXRH", IMAGE = "T3DS";

    public static RgbaImage Read(Stream source, long length, string name)
    {
        var file = new Chunk(string.Empty, source.Position, length);
        var asan = Child(file, ASAN);
        var db = Child(asan, DATABASE);
        var matches = Children(db).Where(c => c.Tag == TEXTURE && Named(c)).Take(MATCH_LIMIT).ToArray();
        if (matches is not [var texture])
            throw new InvalidDataException($"Expected one ASAN texture named {name}.");

        var image = Child(texture, IMAGE);
        source.Position = image.Offset;
        return CtpkTexture.Decode(source, image.Bytes);

        bool Named(Chunk candidate)
        {
            var info = Child(candidate, INFO);
            if (info.Bytes < NAME_OFFSET + NAME_BYTES)
                throw new InvalidDataException("Truncated ASAN texture name.");

            Span<byte> field = stackalloc byte[NAME_BYTES];
            source.Position = info.Offset + NAME_OFFSET;
            source.ReadExactly(field);
            var end = field.IndexOf(TERMINATOR);
            return Encoding.ASCII.GetString(end < START ? field : field[..end]).Equals(name, StringComparison.Ordinal);
        }

        Chunk Child(Chunk parent, string tag)
        {
            var found = Children(parent).Where(c => c.Tag == tag).Take(MATCH_LIMIT).ToArray();
            return found is [var child] ? child : throw new InvalidDataException($"Expected one {tag} chunk under {parent.Tag}.");
        }

        IEnumerable<Chunk> Children(Chunk parent)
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
}
