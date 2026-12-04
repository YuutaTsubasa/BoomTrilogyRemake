using System.Buffers.Binary;

namespace Boom.Remake.Assets.Lyric;

internal static class GlbContainer
{
    private const int WORD = sizeof(int), HEADER = 12, CHUNK_HEADER = 8, MAGIC = 0x46546C67, VERSION = 2;
    private const int JSON = 0x4E4F534A, BIN = 0x004E4942;
    private const byte SPACE = 0x20, BINARY_PADDING = 0;

    public static void Align(MemoryStream stream, byte padding = BINARY_PADDING)
    {
        var count = (int)((WORD - stream.Length % WORD) % WORD);
        stream.Write(Enumerable.Repeat(padding, count).ToArray());
    }

    public static void Write(Stream output, MemoryStream json, MemoryStream binary)
    {
        Align(json, SPACE);
        Align(binary);
        var length = checked((int)(HEADER + CHUNK_HEADER + json.Length + CHUNK_HEADER + binary.Length));
        Number(MAGIC); Number(VERSION); Number(length);
        Chunk(JSON, json);
        Chunk(BIN, binary);

        void Number(int value)
        {
            Span<byte> bytes = stackalloc byte[WORD];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
            output.Write(bytes);
        }

        void Chunk(int type, MemoryStream stream)
        {
            Number(checked((int)stream.Length)); Number(type);
            stream.WriteTo(output);
        }
    }
}
