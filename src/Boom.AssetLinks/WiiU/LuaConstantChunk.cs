using System.Text;

namespace Boom.Remake.Assets.WiiU;

internal readonly record struct LuaConstantChunk(int Registers, uint[] Instructions, object[] Constants)
{
    private const int START = 0, ONE = 1, WORD = sizeof(uint), LINES = WORD * 2, CALL_INFO = 3;
    private const int STRING = 4, NUMBER = 3, MAX_WORDS = 65536, MAX_STRING = 4096;
    private static readonly byte[] HEADER = [0x1b, 0x4c, 0x75, 0x61, 0x51, 0, 1, 4, 4, 4, 4, 0];
    private static readonly UTF8Encoding TEXT = new(false, true);

    public static LuaConstantChunk Read(ReadOnlyMemory<byte> bytes)
    {
        using var stream = new MemoryStream(bytes.ToArray(), writable: false);
        using var reader = new BinaryReader(stream);
        if (!reader.ReadBytes(HEADER.Length).SequenceEqual(HEADER))
            throw new InvalidDataException("Unsupported Wii U Lua chunk format.");

        _ = ReadString();
        _ = reader.ReadBytes(LINES + CALL_INFO);
        var registers = reader.ReadByte();
        var code = Enumerable.Range(START, Count()).Select(_ => reader.ReadUInt32()).ToArray();
        var constants = Enumerable.Range(START, Count()).Select<int, object>(_ => reader.ReadByte() switch
        {
            STRING => ReadString(), NUMBER => reader.ReadSingle(), _ => throw new InvalidDataException("Unexpected Wii U stat constant type.")
        }).ToArray();
        return new(registers, code, constants);

        int Count()
        {
            var count = reader.ReadInt32();
            return count is >= START and <= MAX_WORDS && count <= stream.Length - stream.Position
                ? count : throw new InvalidDataException("Invalid Wii U Lua table size.");
        }

        string ReadString()
        {
            var length = reader.ReadUInt32();
            if (length == START)
                return string.Empty;

            if (length > MAX_STRING || length > stream.Length - stream.Position)
                throw new InvalidDataException("Invalid Wii U Lua string length.");

            var data = reader.ReadBytes((int)length);
            if (data.Last() != byte.MinValue)
                throw new InvalidDataException("Unterminated Wii U Lua string.");

            return TEXT.GetString(data, START, data.Length - ONE);
        }
    }
}
