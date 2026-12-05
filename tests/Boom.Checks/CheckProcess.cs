using System.Diagnostics;

namespace Boom.Checks;

internal readonly record struct CheckProcess(int ExitCode, string Output, string Error)
{
    private const string DOTNET = "dotnet";

    public static CheckProcess Dotnet(string directory, params string[] arguments) =>
        Run(new ProcessStartInfo(DOTNET) { WorkingDirectory = directory }, arguments);

    public static CheckProcess Run(ProcessStartInfo start, params string[] arguments)
    {
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.UseShellExecute = false;
        Array.ForEach(arguments, start.ArgumentList.Add);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start dotnet.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return new(process.ExitCode, output.GetAwaiter().GetResult(), error.GetAwaiter().GetResult());
    }

    public void ExpectExit(int expected) =>
        Microsoft.VisualStudio.TestTools.UnitTesting.Assert.AreEqual(expected, ExitCode, $"{Output}{Environment.NewLine}{Error}");
}
