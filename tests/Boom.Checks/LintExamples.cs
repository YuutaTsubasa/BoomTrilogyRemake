namespace Boom.Checks;

internal static class LintExamples
{
    private const int OVER_LINE_LIMIT = 401;
    public static (string Name, string Body, string? Rule)[] Cases() => EXAMPLES;

    private static readonly (string Name, string Body, string? Rule)[] EXAMPLES =
    [
        ("Number", "public static int Run() => 123;", "YTS0001"),
        ("Comment", "// comment", "YTS0002"),
        ("Utf8", """public static System.ReadOnlySpan<byte> Run() => "hi"u8;""", "YTS0003"),
        ("Constant", "public const int value = 5;", "YTS0004"),
        ("Nested", "public const int VALUE = 5; public class Item {}", "YTS0005"),
        ("Method", "private void Run() {}", "YTS0006"),
        ("Field", "private int Value; public int Run(int input) => Value = input;", "YTS0007"),
        ("Loop", "public void Run(int[] a) { foreach (var x in a) {} }", "YTS0008"),
        ("While", "public void Run(bool b) { while (b) {} }", "YTS0009"),
        ("Pragma", "#pragma warning disable YTS0009\npublic void Run(bool b) { while (b) {} }", "YTS0010"),
        ("Bitwise", "public int Run(int x, int y) => x & y;", "YTS0011"),
        ("Early", "public void Run(bool b) { if (b) System.Console.WriteLine(); }", "YTS0012"),
        ("LongFile", new string('\n', OVER_LINE_LIMIT), "YTS0013"),
        ("Guard", "public static void Run() { throw new System.Exception(); }", "YTS0014"),
        ("MagicChar", "const char VALUE = 'a'; public static bool Match(char c) => c == 'x';", "YTS0015"),
        ("MagicString", """public static bool Match(string s) => s is "rol" or "fi";""", "YTS0015"),
        ("NumericDefault", "public static int Run() => default(int);", "YTS0015"),
        ("ImplicitDefault", "public static int Run() => default;", "YTS0015"),
        ("Tight", "public static int Run(bool flag, int a, int b) { if (flag) return a; return b; }", "YTS0016"),
        ("Good", """
            const char SEP = '.';
            public static string Read(string? text, bool flag)
            {
                if (text is null)
                    throw new System.FormatException("Missing a name.");

                if (flag)
                    return text;

                return text.Contains(SEP) ? text : throw new System.FormatException("Missing separator.");
            }
            """, null)
    ];
}
