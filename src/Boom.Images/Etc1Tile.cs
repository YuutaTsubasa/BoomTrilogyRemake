using System.Buffers.Binary;
using Boom.Remake.IO;

namespace Boom.Remake.Images;

internal static class Etc1Tile
{
    private readonly record struct Color(int Red, int Green, int Blue, int Table);
    private const int BLOCK = 4, BLOCKS = 4, WORD = sizeof(ulong), COMPONENTS = 4, HALF = 2, FIRST = 0;
    public const int COLOR_BYTES = BLOCKS * WORD, ALPHA_COLOR_BYTES = COLOR_BYTES * HALF;
    private const int FLIP = 32, DIFFERENTIAL = 33, TABLE_FIRST = 37, TABLE_SECOND = 34, TABLE_BITS = 3;
    private const int RED = 56, GREEN = 48, BLUE = 40, NIBBLE = 4, FIVE = 5, THREE = 3, SINGLE = 1;
    private const int SIGN = 4, SIGNED_SPAN = 8, FIVE_VALUES = 32, EXPAND_NIBBLE = 17, FIVE_LOW = 4;
    private const int SELECTOR_SIGN = 16, RED_CHANNEL = 0, GREEN_CHANNEL = 1, BLUE_CHANNEL = 2, ALPHA_CHANNEL = 3;
    private static readonly int[] SUB_BLOCKS = Enumerable.Range(FIRST, BLOCKS).ToArray(), TEXELS = Enumerable.Range(FIRST, BLOCK * BLOCK).ToArray();
    private static readonly int[,] MODIFIERS = { { 2, 8 }, { 5, 17 }, { 9, 29 }, { 13, 42 }, { 18, 60 }, { 24, 80 }, { 33, 106 }, { 47, 183 } };

    public static void Decode(ReadOnlyMemory<byte> tile, bool hasAlpha, byte[] rgba, int origin, int stride) =>
        Array.ForEach(SUB_BLOCKS, sub =>
        {
            var source = tile.Span[(sub * (hasAlpha ? WORD + WORD : WORD))..];
            var block = BinaryPrimitives.ReadUInt64LittleEndian(hasAlpha ? source[WORD..] : source);
            var alphas = hasAlpha ? BinaryPrimitives.ReadUInt64LittleEndian(source) : ulong.MaxValue;
            var x = sub % HALF * BLOCK;
            var y = sub / HALF * BLOCK;
            _Block(block, alphas, rgba, origin + y * stride + x * COMPONENTS, stride);
        });

    private static void _Block(ulong block, ulong alphas, byte[] rgba, int origin, int stride)
    {
        var differential = Field(DIFFERENTIAL, SINGLE) != FIRST;
        var flip = Field(FLIP, SINGLE) != FIRST;
        var first = Base(second: false);
        var second = Base(second: true);
        Array.ForEach(TEXELS, texel =>
        {
            var x = texel / BLOCK;
            var y = texel % BLOCK;
            var color = (flip ? y : x) >= HALF ? second : first;
            var modifier = MODIFIERS[color.Table, Field(texel, SINGLE)];
            var delta = Field(SELECTOR_SIGN + texel, SINGLE) == FIRST ? modifier : -modifier;
            var at = origin + y * stride + x * COMPONENTS;
            rgba[at + RED_CHANNEL] = Clamp(color.Red + delta);
            rgba[at + GREEN_CHANNEL] = Clamp(color.Green + delta);
            rgba[at + BLUE_CHANNEL] = Clamp(color.Blue + delta);
            rgba[at + ALPHA_CHANNEL] = (byte)(BitHelper.Field(alphas, texel * NIBBLE, NIBBLE) * EXPAND_NIBBLE);
        });

        Color Base(bool second) => new(_Channel(block, differential, RED, second), _Channel(block, differential, GREEN, second),
            _Channel(block, differential, BLUE, second), Field(second ? TABLE_SECOND : TABLE_FIRST, TABLE_BITS));
        int Field(int at, int count) => (int)BitHelper.Field(block, at, count);
        static byte Clamp(int value) => (byte)Math.Clamp(value, byte.MinValue, byte.MaxValue);
    }

    private static int _Channel(ulong block, bool differential, int component, bool second)
    {
        if (!differential)
            return _Field(block, second ? component : component + NIBBLE, NIBBLE) * EXPAND_NIBBLE;

        var value = _Field(block, component + THREE, FIVE);
        var delta = _Field(block, component, THREE);
        if (second)
            value += delta >= SIGN ? delta - SIGNED_SPAN : delta;
        value = (value + FIVE_VALUES) % FIVE_VALUES;
        return value * SIGNED_SPAN + value / FIVE_LOW;
    }

    private static int _Field(ulong block, int at, int count) => (int)BitHelper.Field(block, at, count);
}
