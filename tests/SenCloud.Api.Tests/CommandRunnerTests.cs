using Microsoft.Extensions.Logging.Abstractions;
using SenCloud.Api.Services;
using Xunit;

namespace SenCloud.Api.Tests;

// These run real processes (echo, printf, false), so they need a Linux or macOS environment
public class CommandRunnerTests
{
    private readonly CommandRunner _runner = new(NullLogger<CommandRunner>.Instance);

    [Fact]
    public async Task RunAsync_ReturnsTrimmedOutput()
    {
        var output = await _runner.RunAsync("echo", ["hello"]);

        Assert.Equal("hello", output);
    }

    [Fact]
    public async Task RunAsync_ThrowsWithExitCodeOnFailure()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _runner.RunAsync("false", []));

        Assert.Contains("exit code 1", ex.Message);
    }

    [Fact]
    public async Task RunAsync_WritesCommandAndOutputToLog()
    {
        var log = new List<string>();

        await _runner.RunAsync("echo", ["hello"], log: text =>
        {
            log.Add(text);
            return Task.CompletedTask;
        });

        var text = string.Concat(log);
        Assert.Contains("$ echo hello", text);
        Assert.Contains("hello\n", text);
    }

    [Fact]
    public async Task RunAsync_StripsTerminalColourCodesFromLog()
    {
        var log = new List<string>();

        await _runner.RunAsync("printf", ["\u001b[36mINFO\u001b[0m done"], log: text =>
        {
            log.Add(text);
            return Task.CompletedTask;
        });

        var text = string.Concat(log);
        Assert.Contains("INFO done", text);
        Assert.DoesNotContain("\u001b", text, StringComparison.Ordinal);
    }
}