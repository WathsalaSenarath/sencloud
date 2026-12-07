using System.Diagnostics;
using System.Text.RegularExpressions;

namespace SenCloud.Api.Services;

/// <summary>
/// Runs command-line tools (git, docker, k3d) without a shell and returns their output.
/// </summary>
public partial class CommandRunner(ILogger<CommandRunner> logger)
{
    public async Task<string> RunAsync(string fileName, IEnumerable<string> args,
        string? workingDirectory = null, Func<string, Task>? log = null, CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo(fileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
        };
        foreach (var arg in args)
            psi.ArgumentList.Add(arg);

        // Fail fast instead of hanging on a credential prompt (e.g. private repositories)
        psi.Environment["GIT_TERMINAL_PROMPT"] = "0";

        var commandLine = $"{fileName} {string.Join(' ', psi.ArgumentList)}";
        logger.LogInformation("Running: {CommandLine}", commandLine);
        if (log is not null)
            await log(StripColour($"$ {commandLine}\n"));

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException($"Could not start {fileName}");

        var stdout = process.StandardOutput.ReadToEndAsync(ct);
        var stderr = process.StandardError.ReadToEndAsync(ct);

        try
        {
            await process.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        var output = await stdout;
        var error = await stderr;

        // Tools like docker write progress to stderr, so both streams belong in the build log
        if (log is not null)
            await log(StripColour(output + error));

        if (process.ExitCode != 0)
            throw new InvalidOperationException(
                $"{fileName} failed (exit code {process.ExitCode}): {Tail(error.Length > 0 ? error : output)}");

        return output.Trim();
    }

    // Terminal colour codes (e.g. from k3d) are noise in a stored log
    [GeneratedRegex(@"\x1B\[[0-9;]*[A-Za-z]")]
    private static partial Regex AnsiCodes();

    private static string StripColour(string text) => AnsiCodes().Replace(text, "");

    // The end of the output is where tools usually report the actual error
    private static string Tail(string text, int max = 1000) =>
        text.Length <= max ? text.Trim() : text[^max..].Trim();
}