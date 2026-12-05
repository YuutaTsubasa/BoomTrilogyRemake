using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LintChecks
{
    private const string PROJECT = "Lint.csproj", EXTENSION = ".cs";
    private const string DIAGNOSTIC = @"(?<file>\w+)\.cs\(\d+,\d+\).*?\b(?<rule>[A-Z]+\d+)\b";
    private const string FILE = "file", RULE = "rule";
    private static readonly Lazy<CheckProcess> BUILD = new(_BuildExamples);

    public static IEnumerable<(string Name, string? Rule)> Cases => LintExamples.Cases().Select(row => (row.Name, row.Rule));

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void CompilerReportsExpectedRule(string name, string? rule)
    {
        const int REJECTED = 1;
        const char RULES = ' ';
        var result = BUILD.Value;
        result.ExpectExit(REJECTED);
        var actual = Regex.Matches(result.Output, DIAGNOSTIC)
            .Where(match => match.Groups[FILE].Value == name)
            .Select(match => match.Groups[RULE].Value).Distinct().ToArray();
        var expected = rule?.Split(RULES) ?? [];
        CollectionAssert.AreEquivalent(expected, actual, result.Output);
    }

    private static CheckProcess _BuildExamples()
    {
        const string ANALYZER = "Boom.Analyzers.dll", BUILD_COMMAND = "build", NO_SERVER = "--disable-build-servers";
        const string SINGLE_NODE = "-m:1", SKIP_AUDIT = "-p:NuGetAudit=false", INCLUDE = "Include", ANALYZER_ITEM = "Analyzer";
        const string PROJECT_ELEMENT = "Project", SDK = "Sdk", DOTNET = "Microsoft.NET.Sdk", PROPERTIES = "PropertyGroup";
        const string FRAMEWORK = "TargetFramework", NET11 = "net11.0", NULLABLE = "Nullable", ENABLE = "enable", ITEMS = "ItemGroup";
        const string PACKAGE = "PackageReference", DISPOSABLES = "IDisposableAnalyzers", VERSION = "Version", EXACT = "[{0}]";
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            var analyzer = Path.Combine(AppContext.BaseDirectory, ANALYZER);
            var project = new XElement(PROJECT_ELEMENT, new XAttribute(SDK, DOTNET),
                new XElement(PROPERTIES, new XElement(FRAMEWORK, NET11), new XElement(NULLABLE, ENABLE)),
                new XElement(ITEMS, new XElement(ANALYZER_ITEM, new XAttribute(INCLUDE, analyzer)),
                    new XElement(PACKAGE, new XAttribute(INCLUDE, DISPOSABLES), new XAttribute(VERSION, string.Format(EXACT, _DisposablesVersion())))));
            project.Save(Path.Combine(temp.FullName, PROJECT));
            Array.ForEach(LintExamples.Cases().ToArray(), example =>
                File.WriteAllText(Path.Combine(temp.FullName, example.Name + EXTENSION), example.Source));
            return CheckProcess.Dotnet(temp.FullName, BUILD_COMMAND, NO_SERVER, SINGLE_NODE, SKIP_AUDIT);
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    private static string _DisposablesVersion()
    {
        const string KEY = "IDisposableAnalyzersVersion";
        return typeof(LintChecks).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(meta => meta.Key == KEY).Value!;
    }
}
