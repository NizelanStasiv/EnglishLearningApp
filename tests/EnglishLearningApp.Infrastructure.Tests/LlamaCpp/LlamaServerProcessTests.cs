using System.Diagnostics;
using EnglishLearningApp.Infrastructure.LlamaCpp;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EnglishLearningApp.Infrastructure.Tests.LlamaCpp;

/// <summary>Uses real Windows processes in place of llama-server.</summary>
public class LlamaServerProcessTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Process_ThatEnds_ReportsExitAndOutput()
    {
        using var process = Start("cmd.exe", "/c", "echo first& echo second 1>&2");

        await process.Exited.WaitAsync(Limit);

        // The output can arrive shortly after the exit event.
        var deadline = Stopwatch.StartNew();
        while (process.RecentOutput.Count < 2 && deadline.Elapsed < Limit)
        {
            await Task.Delay(20);
        }

        Assert.Equal(["first", "second"], process.RecentOutput.Select(line => line.Trim()).Order());
    }

    [Fact]
    public async Task Kill_EndsRunningProcess()
    {
        using var process = Start("ping.exe", "-n", "60", "127.0.0.1");
        Assert.False(process.HasExited);

        await process.KillAsync();

        Assert.True(process.HasExited);
    }

    [Fact]
    public async Task ClosingJob_EndsRunningProcess()
    {
        using var child = Process.Start(new ProcessStartInfo("ping.exe", "-n 60 127.0.0.1") { CreateNoWindow = true })!;
        using (var job = new ChildProcessJob())
        {
            job.Add(child);
        }

        await child.WaitForExitAsync().WaitAsync(Limit);
    }

    [Fact]
    public void Launcher_PassesKeyOnlyThroughEnvironment()
    {
        using var process = new LlamaServerLauncher(NullLogger<LlamaServerLauncher>.Instance).Launch(
            Path.Combine(Environment.SystemDirectory, "cmd.exe"), ["/c", "echo %LLAMA_API_KEY%"], "secret");

        SpinWait.SpinUntil(() => process.RecentOutput.Count > 0, Limit);

        Assert.Equal("secret", Assert.Single(process.RecentOutput).Trim());
    }

    [Fact]
    public async Task ExitCode_IsNullWhileRunningAndSetAfterExit()
    {
        using var running = Start("ping.exe", "-n", "60", "127.0.0.1");
        using var ended = Start("cmd.exe", "/c", "exit 7");

        await ended.Exited.WaitAsync(Limit);

        Assert.Null(running.ExitCode);
        Assert.Equal(7, ended.ExitCode);
        await running.KillAsync();
        Assert.NotNull(running.ExitCode);
    }

    [Fact]
    public void Launcher_PutsAppFolderAtEndOfPath()
    {
        using var process = new LlamaServerLauncher(NullLogger<LlamaServerLauncher>.Instance).Launch(
            Path.Combine(Environment.SystemDirectory, "cmd.exe"), ["/c", "set PATH"], "secret");

        bool IsPath(string line) => line.StartsWith("PATH=", StringComparison.OrdinalIgnoreCase);
        SpinWait.SpinUntil(() => process.RecentOutput.Any(IsPath), Limit);

        Assert.EndsWith(Path.PathSeparator + AppContext.BaseDirectory, process.RecentOutput.Single(IsPath));
    }

    [Theory]
    [InlineData(null, @"C:\app")]
    [InlineData("", @"C:\app")]
    [InlineData(@"C:\a;C:\b", @"C:\a;C:\b;C:\app")]
    [InlineData(@"C:\a;", @"C:\a;C:\app")]
    public void AppendToPath_PutsDirectoryLast(string? path, string expected)
    {
        Assert.Equal(expected, LlamaServerLauncher.AppendToPath(path, @"C:\app"));
    }

    private static LlamaServerProcess Start(string fileName, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(fileName, arguments)
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        return new LlamaServerProcess(startInfo, NullLogger.Instance);
    }
}
