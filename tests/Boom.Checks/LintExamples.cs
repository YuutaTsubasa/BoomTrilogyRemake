namespace Boom.Checks;

internal static class LintExamples
{
    private const int OVER_LINE_LIMIT = 401;
    private const string EXAMPLE_CLASS = "class {0}\n{{\n{1}\n}}";
    private const string FLAG_READER = """
        namespace Boom.Remake.IO;
        internal static partial class BitHelper
        {
            private const uint NO_FLAGS = 0;
            public static bool HasAnyFlags(uint flags, uint mask) => (flags & mask) != NO_FLAGS;
        }
        """;
    private const string FLAG_READER_CASE = "FlagReader";
    private const string FLAG_FIELD_CASE = "FlagField", BITWISE_RULE = "YTS0011";
    private const string FLAG_FIELD = """
        namespace Boom.Remake.IO;
        internal static partial class BitHelper
        {
            public const System.IO.FileAttributes SKIP = System.IO.FileAttributes.Hidden | System.IO.FileAttributes.System;
        }
        """;

    public static IEnumerable<(string Name, string Source, string? Rule)> Cases() =>
        EXAMPLES.Select(row => (row.Name, string.Format(EXAMPLE_CLASS, row.Name, row.Body), row.Rule))
            .Append((FLAG_READER_CASE, FLAG_READER, null))
            .Append((FLAG_FIELD_CASE, FLAG_FIELD, BITWISE_RULE));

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
        ("BooleanOrAssign", "public bool Run(bool hit, bool contact) { hit |= contact; return hit; }", BITWISE_RULE),
        ("NullableBooleanAnd", "public bool? Run(bool? x, bool? y) => x & y;", BITWISE_RULE),
        ("BooleanOr", "public bool Run(bool hit, bool contact) => hit || contact;", null),
        ("InlineNested", "public int Run(bool a, bool b, int x, int y) => a ? x : b ? y : x;", "YTS0017"),
        ("FlatNested", "public int Run(bool a, bool b, int x, int y) => a\n    ? x\n    : b\n    ? y\n    : x;", "YTS0017"),
        ("SkippedIndent", "public int Run(bool a, bool b, int x, int y) => a\n    ? x\n    : b\n            ? y\n            : x;", "YTS0017"),
        ("MisalignedNested", "public int Run(bool a, bool b, int x, int y) => a\n    ? x\n    : b\n        ? y\n      : x;", "YTS0017"),
        ("InlineTrueBranch", "public int Run(bool a, bool b, int x, int y) => a\n    ? (b ? x : y)\n    : y;", "YTS0017"),
        ("NestedBranches", "public int Run(bool a, bool b, int x, int y) => a\n    ? (b\n        ? x\n        : y)\n    : b\n        ? y\n        : x;", null),
        ("InlineConditional", "public int Run(bool a, int x, int y) => a ? x : y;", null),
        ("Early", "public void Run(bool b) { if (b) System.Console.WriteLine(); }", "YTS0012"),
        ("LongFile", new string('\n', OVER_LINE_LIMIT), "YTS0013"),
        ("Guard", "public static void Run() { throw new System.Exception(); }", "YTS0014"),
        ("UnsupportedOverride", "public override string ToString() => throw new System.NotSupportedException();", null),
        ("UnsupportedOverrideBlock", "public override int GetHashCode() { throw new System.NotSupportedException(); }", null),
        ("UnsupportedAccessors", "private abstract class Source { public abstract long Position { get; set; } } "
            + "private sealed class Reader : Source { public override long Position { get => throw new System.NotSupportedException(); set => throw new System.NotSupportedException(); } }", null),
        ("UnsupportedMethod", "public void Run() => throw new System.NotSupportedException();", "YTS0014"),
        ("OverrideOtherThrow", "public override string ToString() => throw new System.InvalidOperationException();", "YTS0014"),
        ("UnsupportedIndexer", "private abstract class Table { public abstract int this[int i] { get; } } "
            + "private sealed class Empty : Table { public override int this[int i] => throw new System.NotSupportedException(); }", null),
        ("UnsupportedEvent", "private abstract class Source { public abstract event System.Action Changed; } "
            + "private sealed class Quiet : Source { public override event System.Action Changed { add => throw new System.NotSupportedException(); remove { throw new System.NotSupportedException(); } } }", "YTS0014"),
        ("UnsupportedFactory", "private static System.NotSupportedException _Build() => new System.PlatformNotSupportedException(); "
            + "public override string ToString() => throw _Build();", "YTS0014"),
        ("DerivedUnsupported", "public override string ToString() => throw new System.PlatformNotSupportedException();", "YTS0014"),
        ("UnsupportedAfterWork", "public override int GetHashCode() { System.Console.WriteLine(); throw new System.NotSupportedException(); }", "YTS0014"),
        ("MagicChar", "const char VALUE = 'a'; public static bool Match(char c) => c == 'x';", "YTS0015"),
        ("MagicString", """public static bool Match(string s) => s is "rol" or "fi";""", "YTS0015"),
        ("Interpolated", """public bool Match(string s) => s == $"rol";""", "YTS0015"),
        ("MixedInterpolation", """public string Label(string id) => $"rol.{id}";""", "YTS0015"),
        ("PureInterpolation", """public string Label(string id) => $"{id}";""", null),
        ("DiagnosticInterpolation", """public void Log(string id) => System.Console.WriteLine($"ID: {id}");""", null),
        ("NamedLiterals", """public static readonly (int, string) VALUE = (42, $"rol");""", null),
        ("AttributeLiterals", """[System.Obsolete("legacy", DiagnosticId = "old")] [System.Runtime.InteropServices.DispId(42)] public void Run() {}""", null),
        ("UnnamedNumber", "public int Run() { int value = 42; return value; }", "YTS0001"),
        ("UnsignedShift", "public int Run(int input, int count) => input >>> count;", "YTS0011"),
        ("BitHelper", "public int ShiftRight(int input, int count) => input >> count;", "YTS0011"),
        ("ArchiveHeader", """
            private const uint COMPRESSED = 0x80;
            public bool IsCompressed(uint flags) => Boom.Remake.IO.BitHelper.HasAnyFlags(flags, COMPRESSED);
            """, null),
        ("NumericDefault", "public static int Run() => default(int);", "YTS0015"),
        ("ImplicitDefault", "public static int Run() => default;", "YTS0015"),
        ("Tight", "public static int Run(bool flag, int a, int b) { if (flag) return a; return b; }", "YTS0016"),
        ("BareRecord", "public sealed record Item(int Count);", "YTS0018"),
        ("BareRecordBody", "public abstract record Item<T> {}", "YTS0018"),
        ("ValueRecord", "public readonly record struct Item(int Count);", null),
        ("MutableRecord", "public record struct Item(int Count);", null),
        ("ReferenceRecord", "public sealed record class Item(int Count);", "YTS0018"),
        ("ReferenceRecordBody", "public abstract record class Item<T> {}", "YTS0018"),
        ("OrdinaryClass", "public sealed class Item {}", null),
        ("RecordInitProperty", "public readonly record struct Item(int Count) { public int Extra { get; init; } }", "YTS0023"),
        ("RecordSetProperty", "public record struct Item(int Count) { public int Extra { get; set; } }", "YTS0023"),
        ("RecordDefaultProperty", "public readonly record struct Item(int Count) { public bool Lit { get; init; } = true; }", "YTS0023"),
        ("PartialRecordProperty", "public readonly partial record struct Item(int Count); public readonly partial record struct Item { public int Extra { get; init; } public void Deconstruct(out int count) => count = Count; }", "YTS0023"),
        ("RecordObjectInitializer", "public readonly record struct Item(bool Count, bool Extra = false) { public void Deconstruct(out bool count, out bool extra) => (count, extra) = (Count, Extra); } public static Item Make() => new(true) { Extra = true };", "YTS0023"),
        ("RecordParameterDefault", "public readonly record struct Item(bool Count, bool Extra = false); public static Item Make() => new(true, Extra: true);", null),
        ("RecordWith", "public readonly record struct Item(bool Count); public static Item Make(Item item) => item with { Count = true };", null),
        ("RecordReadOnly", "public readonly record struct Item(int Count) { public int Twice => Count + Count; public string Name { get; } = nameof(Count); }", null),
        ("RecordNormalized", "public readonly record struct Item(int[] Counts) { public int[] Counts { get; init; } = Counts ?? []; }", null),
        ("RecordPrivateInit", "public readonly record struct Item(int Count) { public int Peak { get; private init; } private int Spare { get; init; } bool Cache { get; init; } public static bool Enabled { get; set; } internal int Legacy { init => Count = value; } public Item Raise() => this with { Peak = Count, Spare = Count }; }", null),
        ("RecordWithoutConstructor", "public readonly record struct Item { public bool Count { get; init; } } public static Item Make() => new() { Count = true };", null),
        ("ClassInitProperty", "public sealed class Item(bool count) { public bool Count { get; } = count; public bool Extra { get; init; } public static Item Make() => new(true) { Extra = true }; }", null),
        ("CrowdedBlock", """
            public int Run(bool a, int x)
            {
                if (a)
                {
                    x++;
                }
                return x;
            }
            """, "YTS0019"),
        ("CrowdedSwitch", """
            public int Run(bool a, int x)
            {
                switch (a)
                {
                    case true:
                        x++;
                        break;
                }
                return x;
            }
            """, "YTS0019"),
        ("CrowdedWhile", """
            public int Run(bool a, bool b, int x)
            {
                if (a)
                {
                    x++;
                }
                while (b)
                {
                    x--;
                }

                return x;
            }
            """, "YTS0009 YTS0019"),
        ("DoWhile", """
            public int Run(bool b, int x)
            {
                do
                {
                    x--;
                }
                while (b);

                return x;
            }
            """, "YTS0009"),
        ("RoomyBlock", """
            public int Run(int x)
            {
                using (var stream = new System.IO.MemoryStream())
                {
                    x++;
                }

                return x;
            }
            """, null),
        ("JoinedBlocks", """
            public int Run(bool a, int x)
            {
                if (a)
                {
                    x++;
                }
                else
                {
                    try
                    {
                        x--;
                    }
                    catch (System.Exception)
                    {
                        x--;
                    }
                    finally
                    {
                        x++;
                    }
                }

                System.Func<int> read = () =>
                {
                    return x;
                };
                return read();
            }
            """, null),
        ("DeepNesting", """
            public int Run(bool a, int x)
            {
                if (a)
                {
                    lock (this)
                    {
                        using (var stream = new System.IO.MemoryStream())
                        {
                            if (a)
                                x++;
                        }
                    }
                }

                return x;
            }
            """, "YTS0020"),
        ("ThreeLevels", """
            public int Run(bool a, bool b, int x)
            {
                if (a)
                {
                    x++;
                }
                else if (b)
                {
                    try
                    {
                        if (a)
                            x--;
                    }
                    finally
                    {
                        x++;
                    }
                }

                return x;
            }
            """, null),
        ("LambdaRestarts", """
            public System.Func<int> Run(bool a, int x)
            {
                if (a)
                {
                    lock (this)
                    {
                        if (a)
                        {
                            return () =>
                            {
                                if (a)
                                    return x;

                                return x;
                            };
                        }
                    }
                }

                return () => x;
            }
            """, null),
        ("LeakedFile", "public static long Run(string path) => System.IO.File.OpenRead(path).Length;", "IDISP004"),
        ("DisposedFile", """
            public static long Run(string path)
            {
                using var file = System.IO.File.OpenRead(path);
                return file.Length;
            }
            """, null),
        ("ExplainedFile", """
            [System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers.Correctness", "IDISP004", Justification = "The process exits next.")]
            public static long Run(string path) => System.IO.File.OpenRead(path).Length;
            """, null),
        ("TangledMethod", """
            public int Run(bool a, bool b, bool c, int x)
            {
                if (a && b || c)
                    x++;
                if (a || b && c)
                    x++;
                if (a && b || c && a)
                    x++;
                if (b && c || a)
                    x++;
                if (c && a || b)
                    x++;

                return x;
            }
            """, "YTS0022"),
        ("FifteenPoints", """
            public int Run(bool a, bool b, bool c, int x)
            {
                if (a && b || c)
                    x++;
                if (a || b && c)
                    x++;
                if (a && b || c && a)
                    x++;
                if (b && c || a)
                    x++;
                if (c && a)
                    x++;

                return x;
            }
            """, null),
        ("GroupedChain", """
            public int Run(bool a, bool b, bool c, int x)
            {
                if (a && b || c)
                    x++;
                if (a || b && c)
                    x++;
                if (a && b || c && a)
                    x++;
                if (b && c || a)
                    x++;
                if (c && (a && b))
                    x++;

                return x;
            }
            """, null),
        ("GroupedMix", """
            public int Run(bool a, bool b, bool c, int x)
            {
                if (a && b || c)
                    x++;
                if (a || b && c)
                    x++;
                if (a && b || c && a)
                    x++;
                if (b && c || a)
                    x++;
                if (c && (a || b))
                    x++;

                return x;
            }
            """, "YTS0022"),
        ("GroupedPattern", """
            const int ONE = 1, TWO = 2, THREE = 3;
            public int Run(bool a, bool b, bool c, int x)
            {
                if (a && b || c)
                    x++;
                if (a || b && c)
                    x++;
                if (a && b || c && a)
                    x++;
                if (b && c || a)
                    x++;
                if (x is ONE or (TWO or THREE))
                    x++;

                return x;
            }
            """, null),
        ("GroupedPatternMix", """
            const int ONE = 1, TWO = 2, THREE = 3;
            public int Run(bool a, bool b, bool c, int x)
            {
                if (a && b || c)
                    x++;
                if (a || b && c)
                    x++;
                if (a && b || c && a)
                    x++;
                if (b && c || a)
                    x++;
                if (x is ONE or (> TWO and < THREE))
                    x++;

                return x;
            }
            """, "YTS0022"),
        ("NullShorthand", """
            public string Run(string? a, string? b, string? c, string? d)
            {
                var first = a ?? b ?? c ?? d ?? a?.Trim() ?? b?.Trim() ?? c?.Trim() ?? d?.Trim();
                var second = d ?? c ?? b ?? a ?? d?.Trim() ?? c?.Trim() ?? b?.Trim() ?? a?.Trim();
                var third = first ?? second ?? a?.ToUpperInvariant() ?? b?.ToUpperInvariant() ?? string.Empty;
                return third;
            }
            """, null),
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
