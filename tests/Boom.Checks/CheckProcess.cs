using System.Diagnostics;

namespace Boom.Checks;

internal sealed record CheckProcess(int ExitCode, string Output, string Error)
{
    public static CheckProcess Dotnet(string directory, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        Array.ForEach(arguments, start.ArgumentList.Add);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start dotnet.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return new(process.ExitCode, output.GetAwaiter().GetResult(), error.GetAwaiter().GetResult());
    }

    public void Expect(bool condition, string expectation)
    {
        if (!condition)
            throw new InvalidOperationException($"{expectation}{Environment.NewLine}Exit {ExitCode}{Environment.NewLine}{Output}{Error}");
    }
}
