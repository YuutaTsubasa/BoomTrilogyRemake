using System.Numerics;
using System.Text.Json;
using Boom.Remake.Display.Hud;

namespace Boom.Remake.Player.Lyric;

public sealed class LyricTips(IReadOnlyDictionary<string, string> table)
{
    public const string ASSET_ID = "rol.text.en";
    private const string MOVE = "$inputRoadMove", JUMP = "$inputRoadJump", PAD_MOVE = "Left Stick", PAD_JUMP = "A", KEY_MOVE = "A / D", KEY_JUMP = "Space";
    private const string SPACE = " ";
    private const float RIGHT = .04f, TOP = .5f, WIDTH = .3f, SIZE = .035f, LEADING = 1.25f, SHADOW = .06f;
    private const int FIRST = 0, NEXT = 1;

    public static LyricTips? Read(Func<string, byte[]?> read) =>
        read(ASSET_ID) is byte[] bytes && JsonSerializer.Deserialize(bytes, LyricTipsJsonContext.Default.DictionaryStringString) is {} table ? new(table) : null;

    public string? Text(string? id, bool gamepad) => id != null && table.TryGetValue(id, out var text)
        ? text.Replace(MOVE, gamepad ? PAD_MOVE : KEY_MOVE, StringComparison.Ordinal).Replace(JUMP, gamepad ? PAD_JUMP : KEY_JUMP, StringComparison.Ordinal)
        : null;

    public static HudQuad[] Quads(HudFont font, string text, uint width, uint height)
    {
        var size = height * SIZE;
        var right = width - height * RIGHT;
        var lines = text.Split(SPACE).Aggregate(new List<string>(), (rows, word) =>
        {
            if (rows.Count > FIRST && font.Measure(rows[^NEXT] + SPACE + word, size) <= width * WIDTH)
                rows[^NEXT] += SPACE + word;
            else
                rows.Add(word);

            return rows;
        });
        var shadow = Vector2.One * size * SHADOW;
        return lines.SelectMany((line, row) =>
        {
            var corner = new Vector2(right - font.Measure(line, size), height * TOP + row * size * LEADING);
            return font.Line(line, corner + shadow, size, LyricHud.NAVY).Concat(font.Line(line, corner, size, LyricHud.WHITE));
        }).ToArray();
    }
}
