using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Boom.Checks;

internal static class LintChecks
{
    public static void Run()
    {
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            var analyzer = Path.Combine(AppContext.BaseDirectory, "Boom.Analyzers.dll");
            var project = new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"),
                new XElement("PropertyGroup", new XElement("TargetFramework", "net11.0"), new XElement("Nullable", "enable")),
                new XElement("ItemGroup", new XElement("Analyzer", new XAttribute("Include", analyzer))));
            project.Save(Path.Combine(temp.FullName, "Lint.csproj"));
            var expected = new HashSet<(string File, string Id)>();
            foreach (var (name, body, rule) in LintExamples.Cases())
            {
                File.WriteAllText(Path.Combine(temp.FullName, name + ".cs"), $"class {name}\n{{\n{body}\n}}");
                if (rule != null)
                    expected.Add((name, rule));
            }
            var result = CheckProcess.Dotnet(temp.FullName, "build", "--disable-build-servers", "-m:1", "-p:NuGetAudit=false");
            var found = Regex.Matches(result.Output, @"(\w+)\.cs\(\d+,\d+\).*?\b([A-Z]+\d+)\b")
                .Select(m => (m.Groups[1].Value, m.Groups[2].Value)).ToHashSet();
            result.Expect(result.ExitCode != 0 && expected.SetEquals(found), "Unexpected compiler diagnostics.");
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }
}
