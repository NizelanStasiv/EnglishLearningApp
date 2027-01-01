using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.LlamaCpp;

internal interface ILlamaServerLauncher
{
    /// <summary>Starts the server. The key goes through the environment, so other users cannot read it.</summary>
    ILlamaServerProcess Launch(string serverPath, IReadOnlyList<string> arguments, string apiKey);
}

internal interface ILlamaServerProcess : IDisposable
{
    bool HasExited { get; }

    /// <summary>Completes when the process ends for any reason.</summary>
    Task Exited { get; }

    /// <summary>The exit code of an ended process, or null if it is not known.</summary>
    int? ExitCode => null;

    /// <summary>The last output lines, for diagnostics.</summary>
    IReadOnlyList<string> RecentOutput { get; }

    /// <summary>Ends the process and waits until the system releases its memory.</summary>
    Task KillAsync();
}

internal sealed class LlamaServerLauncher(ILogger<LlamaServerLauncher> logger) : ILlamaServerLauncher
{
    public ILlamaServerProcess Launch(string serverPath, IReadOnlyList<string> arguments, string apiKey)
    {
        var startInfo = new ProcessStartInfo(serverPath)
        {
            WorkingDirectory = Path.GetDirectoryName(serverPath),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment["LLAMA_API_KEY"] = apiKey;

        // The installer puts the Visual C++ runtime DLLs next to the app. The engine package has none.
        startInfo.Environment.TryGetValue("PATH", out var path);
        startInfo.Environment["PATH"] = AppendToPath(path, AppContext.BaseDirectory);
        return new LlamaServerProcess(startInfo, logger);
    }

    /// <summary>Puts the folder at the end, so that all other folders keep their priority.</summary>
    internal static string AppendToPath(string? path, string directory) =>
        string.IsNullOrEmpty(path) ? directory : $"{path.TrimEnd(Path.PathSeparator)}{Path.PathSeparator}{directory}";
}

internal sealed class LlamaServerProcess : ILlamaServerProcess
{
    private const int RecentLineLimit = 100;

    private readonly Process _process;
    private readonly ChildProcessJob _job;
    private readonly ILogger _logger;
    private readonly Queue<string> _recentOutput = new();
    private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public LlamaServerProcess(ProcessStartInfo startInfo, ILogger logger)
    {
        _logger = logger;
        _job = new ChildProcessJob();
        _process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        _process.OutputDataReceived += OnOutput;
        _process.ErrorDataReceived += OnOutput;
        _process.Exited += (_, _) => _exited.TrySetResult();
        try
        {
            _process.Start();
            _job.Add(_process);
            _process.BeginOutputReadLine();
            _process.BeginErrorReadLine();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public bool HasExited => _exited.Task.IsCompleted;

    public Task Exited => _exited.Task;

    public int? ExitCode => HasExited ? _process.ExitCode : null;

    public IReadOnlyList<string> RecentOutput
    {
        get
        {
            lock (_recentOutput)
            {
                return [.. _recentOutput];
            }
        }
    }

    public async Task KillAsync()
    {
        if (!HasExited)
        {
            try
            {
                _process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // The process ended before the call.
            }
        }

        await _exited.Task.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
    }

    public void Dispose()
    {
        // Closing the job ends a process that still runs.
        _job.Dispose();
        _process.Dispose();
    }

    private void OnOutput(object sender, DataReceivedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.Data))
        {
            return;
        }

        _logger.LogDebug("llama-server: {Line}", e.Data);
        lock (_recentOutput)
        {
            _recentOutput.Enqueue(e.Data);
            if (_recentOutput.Count > RecentLineLimit)
            {
                _recentOutput.Dequeue();
            }
        }
    }
}
