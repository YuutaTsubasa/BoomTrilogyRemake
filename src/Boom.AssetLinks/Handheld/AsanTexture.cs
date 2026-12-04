using System.Text;
using Boom.Remake.Images;

namespace Boom.Remake.Assets.Handheld;

internal static class AsanTexture
{
    private const int START = 0, MATCH_LIMIT = 2;
    private const int NAME_OFFSET = 12, NAME_BYTES = 32;
    private const byte TERMINATOR = 0;
    private const string ASAN = "ASAN", DATABASE = "ASDB", TEXTURE = "TEXR", INFO = "TXRH", IMAGE = "T3DS";

    public static RgbaImage Read(Stream source, long length, string name)
    {
        var chunks = new AsanChunks(source);
        var file = new Chunk(string.Empty, source.Position, length);
        var asan = chunks.Child(file, ASAN);
        var db = chunks.Child(asan, DATABASE);
        var matches = chunks.Children(db).Where(c => c.Tag == TEXTURE && Named(c)).Take(MATCH_LIMIT).ToArray();
        if (matches is not [var texture])
            throw new InvalidDataException($"Expected one ASAN texture named {name}.");

        var image = chunks.Child(texture, IMAGE);
        source.Position = image.Offset;
        return CtpkTexture.Decode(source, image.Bytes);

        bool Named(Chunk candidate)
        {
            var info = chunks.Child(candidate, INFO);
            if (info.Bytes < NAME_OFFSET + NAME_BYTES)
                throw new InvalidDataException("Truncated ASAN texture name.");

            Span<byte> field = stackalloc byte[NAME_BYTES];
            source.Position = info.Offset + NAME_OFFSET;
            source.ReadExactly(field);
            var end = field.IndexOf(TERMINATOR);
            return Encoding.ASCII.GetString(end < START ? field : field[..end]).Equals(name, StringComparison.Ordinal);
        }
    }
}
