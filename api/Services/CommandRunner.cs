using System.Diagnostics;

namespace SenCloud.Api.Services;

// Runs a command-line program (git, docker, k3d) and returns its output.
public class CommandRunner(ILogger<CommandRunner> logger)
{
    public async Task<string> RunAsync(string fileName, IEnumerable<string> args,
        string? workingDirectory = null, CancellationToken ct = default)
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

        // Never let git stop and wait for a username/password (e.g. private repos)
        psi.Environment["GIT_TERMINAL_PROMPT"] = "0";

        logger.LogInformation("Running: {Command} {Args}", fileName, string.Join(' ', psi.ArgumentList));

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

        if (process.ExitCode != 0)
            throw new InvalidOperationException(
                $"{fileName} failed (exit code {process.ExitCode}): {Tail(error.Length > 0 ? error : output)}");

        return output.Trim();
    }

    // Keep only the end of long error output — that's where the real error usually is
    private static string Tail(string text, int max = 1000) =>
        text.Length <= max ? text.Trim() : text[^max..].Trim();
}