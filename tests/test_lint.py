"""Compile small, independent sources with the analyzer used by the Release build."""
from pathlib import Path
import re
import subprocess
import tempfile
import unittest
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
ANALYZER = ROOT / "src/Boom.Analyzers/bin/Release/net11.0/Boom.Analyzers.dll"


class LintTests(unittest.TestCase):
    def test_compiler_diagnostics(self):
        sources = {
            "LongFile": ("class LongFile {}", "YTS0013"),
            "Guard": ("public static void Run() { throw new System.Exception(); }", "YTS0014"),
            "MagicChar": ("const char VALUE = 'a'; public static bool Match(char c) => c == 'x';", "YTS0015"),
            "MagicString": ('public static bool Match(string s) => s is "rol" or "fi";', "YTS0015"),
            "NumericDefault": ("public static int Run() => default(int);", "YTS0015"),
            "ImplicitDefault": ("public static int Run() => default;", "YTS0015"),
            "Tight": ("public static int Run(bool flag, int a, int b) { if (flag) return a; return b; }", "YTS0016"),
            "Number": ("public static int Run() => 123;", "YTS0001"),
            "Comment": ("// comment", "YTS0002"),
            "Utf8": ('public static System.ReadOnlySpan<byte> Run() => "hi"u8;', "YTS0003"),
            "Constant": ("public const int value = 5;", "YTS0004"),
            "Nested": ("public const int VALUE = 5; public class Item {}", "YTS0005"),
            "Method": ("private void Run() {}", "YTS0006"),
            "Field": ("private int Value; public int Run(int input) => Value = input;", "YTS0007"),
            "Loop": ("public void Run(int[] a) { foreach (var x in a) {} }", "YTS0008"),
            "While": ("public void Run(bool b) { while (b) {} }", "YTS0009"),
            "Pragma": ("#pragma warning disable YTS0009\npublic void Run(bool b) { while (b) {} }", "YTS0010"),
            "Bitwise": ("public int Run(int x, int y) => x & y;", "YTS0011"),
            "Early": ("public void Run(bool b) { if (b) System.Console.WriteLine(); }", "YTS0012"),
            "Good": ("""const char SEP = '.';
public static string Read(string? text, bool flag)
{
    if (text is null)
        throw new System.FormatException("Missing a name.");

    if (flag)
        return text;

    return text.Contains(SEP) ? text : throw new System.FormatException("Missing separator.");
}""", None),
        }
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            project = ET.Element("Project", Sdk="Microsoft.NET.Sdk")
            properties = ET.SubElement(project, "PropertyGroup")
            ET.SubElement(properties, "TargetFramework").text = "net11.0"
            ET.SubElement(properties, "Nullable").text = "enable"
            ET.SubElement(ET.SubElement(project, "ItemGroup"), "Analyzer", Include=str(ANALYZER))
            ET.ElementTree(project).write(root / "Lint.csproj")
            for name, (body, _) in sources.items():
                source = body + "\n" * 401 if name == "LongFile" else f"class {name} {{\n{body}\n}}"
                (root / (name + ".cs")).write_text(source)
            run = subprocess.run(["dotnet", "build", "--disable-build-servers", "-m:1", "-p:NuGetAudit=false"],
                                 cwd=root, capture_output=True, text=True, errors="replace")
            self.assertNotEqual(run.returncode, 0)
            expected = {(name, rule) for name, (_, rule) in sources.items() if rule}
            found = set(re.findall(r"(\w+)\.cs\(\d+,\d+\).*?\b([A-Z]+\d+)\b", run.stdout))
            self.assertEqual(expected, found, run.stdout)


if __name__ == "__main__":
    unittest.main()
