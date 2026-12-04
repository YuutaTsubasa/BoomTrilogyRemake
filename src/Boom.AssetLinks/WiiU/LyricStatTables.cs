using System.Text;
using Boom.Remake.IO;

namespace Boom.Remake.Assets.WiiU;

internal static class LyricStatTables
{
    private const int START = 0, NEXT = 1, OP_BITS = 6, A_BITS = 8, BC_BITS = 9, A = OP_BITS, C = A + A_BITS, B = C + BC_BITS;
    private const int CONSTANT = 256, MAX_TEXT = 4096;
    private const int LOAD_CONSTANT = 1, READ_FIELD = 6, SET_GLOBAL = 7, SET_FIELD = 9, NEW_TABLE = 10, CONCAT = 21, RETURN = 30;
    private const string GLOBAL = "BRBUserStats", UNIQUE = "Unique";

    public static Dictionary<string, object> Unique(LuaConstantChunk chunk)
    {
        var registers = new object?[chunk.Registers];
        Dictionary<string, object>? global = null;
        var ended = chunk.Instructions.Any(word =>
        {
            var op = (int)BitHelper.ReadField(word, START, OP_BITS);
            var a = (int)BitHelper.ReadField(word, A, A_BITS);
            var b = (int)BitHelper.ReadField(word, B, BC_BITS);
            var c = (int)BitHelper.ReadField(word, C, BC_BITS);
            var bx = (int)BitHelper.ReadField(word, C, BC_BITS + BC_BITS);
            if (a >= registers.Length)
                throw new InvalidDataException("Wii U stat register out of range.");

            switch (op)
            {
                case NEW_TABLE: registers[a] = new Dictionary<string, object>(); break;
                case LOAD_CONSTANT: registers[a] = _Value(bx, chunk.Constants); break;
                case READ_FIELD: registers[a] = _Table(_Value(b, registers)).GetValueOrDefault(_Text(Operand(c))); break;
                case SET_FIELD: _Table(registers[a])[_Text(Operand(b))] = Operand(c); break;
                case SET_GLOBAL when _Value(bx, chunk.Constants) is GLOBAL: global = _Table(registers[a]); break;
                case CONCAT:
                    if (c < b || c >= registers.Length)
                        throw new InvalidDataException("Invalid operands for a Wii U stat name.");

                    var builder = new StringBuilder();
                    Array.ForEach(Enumerable.Range(b, c - b + NEXT).ToArray(), i =>
                    {
                        var part = _Text(registers[i]);
                        if (part.Length > MAX_TEXT - builder.Length)
                            throw new InvalidDataException("Wii U stat name exceeds its limit.");

                        builder.Append(part);
                    });
                    registers[a] = builder.ToString();
                    break;
                case RETURN: return true;
                default: throw new InvalidDataException("Unexpected instruction in the Wii U stat definition table.");
            }
            return false;
        });
        return ended ? _Table(global?.GetValueOrDefault(UNIQUE)) : throw new InvalidDataException("Incomplete Wii U stat table.");

        object Operand(int index) => index >= CONSTANT ? _Value(index - CONSTANT, chunk.Constants) : _Value(index, registers);
    }

    private static object _Value(int index, object?[] values) => index < values.Length && values[index] is {} value
        ? value : throw new InvalidDataException("Unknown Wii U stat constant or register.");

    private static string _Text(object? value) => value as string ?? throw new InvalidDataException("Expected Wii U stat text.");
    private static Dictionary<string, object> _Table(object? value) => value as Dictionary<string, object> ?? throw new InvalidDataException("Expected a Wii U stat table.");
}
