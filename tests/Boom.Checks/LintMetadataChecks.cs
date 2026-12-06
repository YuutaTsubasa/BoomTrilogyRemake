using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Boom.Checks;

[TestClass]
public sealed class LintMetadataChecks
{
    private const string LIBRARY_PROJECT = """
        <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>
        """;
    private const string LIBRARY = """
        public readonly record struct Generated(bool Active);
        public readonly record struct Manual(bool Active) { public void Deconstruct(out bool active) => active = Active; }
        """;
    private const string CONSUMER_PROJECT = """
        <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
        <ItemGroup><ProjectReference Include="../Library/Library.csproj" /><Analyzer Include="{0}" /></ItemGroup></Project>
        """;
    private const string GENERATED_USE = "class GeneratedUse { public static Generated Make() => new(false) { Active = true }; }";
    private const string MANUAL_USE = "class ManualUse { public static Manual Make() => new(false) { Active = true }; }";

    [TestMethod]
    public void InitializersOnCompiledRecordsAreReportedUnlessTheRecordWritesItsOwnDeconstruct()
    {
        const string ANALYZER = "Boom.Analyzers.dll", BUILD = "build", NO_SERVER = "--disable-build-servers", SINGLE_NODE = "-m:1", SKIP_AUDIT = "-p:NuGetAudit=false";
        const string LIBRARY_NAME = "Library", CONSUMER_NAME = "Consumer", LIBRARY_FILE = "Library.csproj", CONSUMER_FILE = "Consumer.csproj";
        const string RECORDS = "Records.cs", GENERATED = "GeneratedUse.cs", MANUAL = "ManualUse.cs", REPORTED = @"GeneratedUse\.cs\(\d+,\d+\): error YTS0023";
        const int REJECTED = 1;
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            var library = temp.CreateSubdirectory(LIBRARY_NAME).FullName;
            var consumer = temp.CreateSubdirectory(CONSUMER_NAME).FullName;
            File.WriteAllText(Path.Combine(library, LIBRARY_FILE), LIBRARY_PROJECT);
            File.WriteAllText(Path.Combine(library, RECORDS), LIBRARY);
            File.WriteAllText(Path.Combine(consumer, CONSUMER_FILE), string.Format(CONSUMER_PROJECT, Path.Combine(AppContext.BaseDirectory, ANALYZER)));
            File.WriteAllText(Path.Combine(consumer, GENERATED), GENERATED_USE);
            File.WriteAllText(Path.Combine(consumer, MANUAL), MANUAL_USE);
            var result = CheckProcess.Dotnet(consumer, BUILD, NO_SERVER, SINGLE_NODE, SKIP_AUDIT);
            result.ExpectExit(REJECTED);
            StringAssert.Matches(result.Output, new(REPORTED));
            Assert.IsFalse(result.Output.Contains(MANUAL, StringComparison.Ordinal), result.Output);
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }
}
