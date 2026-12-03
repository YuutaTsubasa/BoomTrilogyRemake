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
            "LongFile": ("class LongFile {}", "BOOM001"),
            "Guard": ("public static void Run() { throw new System.Exception(); }", "BOOM002"),
            "MagicChar": ("const char VALUE = 'a'; public static bool Match(char c) => c == 'x';", "BOOM003"),
            "MagicString": ('public static bool Match(string s) => s is "rol" or "fi";', "BOOM003"),
            "NumericDefault": ("public static int Run() => default(int);", "BOOM003"),
            "ImplicitDefault": ("public static int Run() => default;", "BOOM003"),
            "Tight": ("public static int Run(bool flag, int a, int b) { if (flag) return a; return b; }", "BOOM004"),
            "OldRule": ("public static int Run() => 123;", "FRR001"),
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
            found = set(re.findall(r"(\w+)\.cs\(\d+,\d+\).*?\b((?:BOOM|FRR|CS)\d+)\b", run.stdout))
            self.assertEqual(expected, found, run.stdout)


if __name__ == "__main__":
    unittest.main()
