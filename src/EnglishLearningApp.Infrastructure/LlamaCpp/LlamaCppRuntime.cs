using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.LlamaCpp;

/// <summary>Runs one llama-server process and talks to it through its local HTTP API.</summary>
internal sealed class LlamaCppRuntime(
    LlamaCppPackageManager packageManager,
    ILlamaServerLauncher launcher,
    IHttpClientFactory httpClientFactory,
    LlamaCppOptions options,
    ILogger<LlamaCppRuntime> logger) : ILocalModelRuntime, IDisposable
{
    public const string HttpClientName = "LlamaServer";

    private const string CompletionPath = "v1/chat/completions";

    // Windows ends a process with this code if it cannot find a DLL (STATUS_DLL_NOT_FOUND).
    private const int DllNotFoundExitCode = unchecked((int)0xC0000135);

    private Session? _session;

    public event EventHandler? StoppedUnexpectedly;

    public async Task StartAsync(ModelRuntimeConfiguration configuration, CancellationToken cancellationToken = default)
    {
        if (_session is { Process.HasExited: false })
        {
            throw new ModelRuntimeException(ModelRuntimeError.Busy, "A model is already running.");
        }

        var serverPath = packageManager.FindServer(configuration.Backend)
            ?? throw new ModelRuntimeException(
                ModelRuntimeError.RuntimeNotInstalled, $"No installed package supports {configuration.Backend}.");

        var port = FindFreePort();
        var apiKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        ILlamaServerProcess process;
        try
        {
            process = launcher.Launch(serverPath, LlamaServerArguments.Build(configuration, port), apiKey);
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or IOException)
        {
            throw new ModelRuntimeException(ModelRuntimeError.StartupFailed, "llama-server could not start.", exception);
        }

        var session = new Session(process, new Uri($"http://127.0.0.1:{port}/"), apiKey);
        try
        {
            await WaitUntilReadyAsync(session, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await EndSessionAsync(session).ConfigureAwait(false);
            throw;
        }

        _session = session;
        _ = WatchAsync(session);
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        // Clearing the field first tells WatchAsync that the exit is expected.
        var session = Interlocked.Exchange(ref _session, null);
        if (session is not null)
        {
            await EndSessionAsync(session).ConfigureAwait(false);
        }
    }

    public Task<bool> IsRunningAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_session is { Process.HasExited: false });

    public async Task<ModelResponse> GenerateAsync(ModelRequest request, CancellationToken cancellationToken = default)
    {
        var session = GetSession();
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var client = CreateClient(session);
            using var response = await client.PostAsJsonAsync(
                CompletionPath, LlamaChatProtocol.CreateRequest(request, stream: false), cancellationToken).ConfigureAwait(false);
            await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var (text, tokens) = LlamaChatProtocol.ParseResponse(json);
            return new ModelResponse { Text = text, TokensGenerated = tokens, GenerationTime = stopwatch.Elapsed };
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw await ConnectionLostAsync(session, exception).ConfigureAwait(false);
        }
    }

    public async IAsyncEnumerable<string> GenerateStreamingAsync(
        ModelRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var session = GetSession();
        using var client = CreateClient(session);
        using var response = await SendStreamingAsync(client, session, request, cancellationToken).ConfigureAwait(false);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(stream);

        // Each event is one "data: {json}" line. The stream ends with "data: [DONE]".
        while (true)
        {
            var line = await ReadLineAsync(reader, session, cancellationToken).ConfigureAwait(false)
                ?? throw await ConnectionLostAsync(session, null).ConfigureAwait(false);
            if (!line.StartsWith("data:", StringComparison.Ordinal))
            {
                continue;
            }

            var data = line["data:".Length..].Trim();
            if (data == "[DONE]")
            {
                yield break;
            }

            var text = LlamaChatProtocol.ParseStreamEvent(data);
            if (text.Length > 0)
            {
                yield return text;
            }
        }
    }

    public void Dispose() => Interlocked.Exchange(ref _session, null)?.Process.Dispose();

    private async Task WaitUntilReadyAsync(Session session, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(options.StartupTimeout);
        using var client = CreateClient(session);
        try
        {
            while (true)
            {
                if (session.Process.HasExited)
                {
                    throw CreateStartupError(session);
                }

                if (await IsHealthyAsync(client, timeout.Token).ConfigureAwait(false))
                {
                    return;
                }

                await Task.WhenAny(session.Process.Exited, Task.Delay(options.HealthCheckInterval, timeout.Token))
                    .ConfigureAwait(false);
                timeout.Token.ThrowIfCancellationRequested();
            }
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ModelRuntimeException(
                ModelRuntimeError.StartupFailed, "The model did not load within the time limit.", exception);
        }
    }

    private static async Task<bool> IsHealthyAsync(HttpClient client, CancellationToken cancellationToken)
    {
        try
        {
            // The server returns 503 while the model loads.
            using var response = await client.GetAsync("health", cancellationToken).ConfigureAwait(false);
            return response.StatusCode == HttpStatusCode.OK;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private ModelRuntimeException CreateStartupError(Session session)
    {
        var output = session.Process.RecentOutput;
        var exitCode = session.Process.ExitCode;
        logger.LogError("llama-server ended during startup with exit code 0x{ExitCode:X8}. Output:\n{Output}",
            exitCode, string.Join('\n', output));
        if (exitCode == DllNotFoundExitCode)
        {
            const string reason = "llama-server could not start because a required DLL is missing. "
                + "Install the Microsoft Visual C++ Redistributable.";
            logger.LogError(reason);
            return new ModelRuntimeException(ModelRuntimeError.MissingDependency, reason);
        }

        var isMemoryError = output.Any(line =>
            line.Contains("out of memory", StringComparison.OrdinalIgnoreCase)
            || line.Contains("failed to allocate", StringComparison.OrdinalIgnoreCase)
            || line.Contains("OutOfDeviceMemory", StringComparison.OrdinalIgnoreCase));
        return isMemoryError
            ? new ModelRuntimeException(ModelRuntimeError.InsufficientMemory, "llama-server had not enough memory.")
            : new ModelRuntimeException(ModelRuntimeError.StartupFailed, "llama-server ended during startup.");
    }

    private async Task WatchAsync(Session session)
    {
        await session.Process.Exited.ConfigureAwait(false);
        if (Interlocked.CompareExchange(ref _session, null, session) != session)
        {
            return;
        }

        logger.LogError("llama-server ended unexpectedly. Output:\n{Output}",
            string.Join('\n', session.Process.RecentOutput));
        session.Process.Dispose();
        StoppedUnexpectedly?.Invoke(this, EventArgs.Empty);
    }

    private static async Task EndSessionAsync(Session session)
    {
        try
        {
            await session.Process.KillAsync().ConfigureAwait(false);
        }
        finally
        {
            session.Process.Dispose();
        }
    }

    private static async Task<HttpResponseMessage> SendStreamingAsync(
        HttpClient client, Session session, ModelRequest request, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, CompletionPath)
        {
            Content = JsonContent.Create(LlamaChatProtocol.CreateRequest(request, stream: true))
        };
        HttpResponseMessage? response = null;
        try
        {
            response = await client
                .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
            return response;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            response?.Dispose();
            throw await ConnectionLostAsync(session, exception).ConfigureAwait(false);
        }
        catch
        {
            response?.Dispose();
            throw;
        }
    }

    private static async Task<string?> ReadLineAsync(
        StreamReader reader, Session session, CancellationToken cancellationToken)
    {
        try
        {
            return await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw await ConnectionLostAsync(session, exception).ConfigureAwait(false);
        }
    }

    /// <summary>Waits briefly for the exit notification, which can arrive after the connection closes.</summary>
    private static async Task<ModelRuntimeException> ConnectionLostAsync(Session session, Exception? exception)
    {
        await Task.WhenAny(session.Process.Exited, Task.Delay(TimeSpan.FromSeconds(1))).ConfigureAwait(false);
        return session.Process.HasExited
            ? new ModelRuntimeException(ModelRuntimeError.Crashed, "llama-server ended during generation.", exception)
            : new ModelRuntimeException(ModelRuntimeError.InvalidResponse, "llama-server closed the connection.", exception);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw LlamaChatProtocol.CreateError(body);
        }
    }

    private Session GetSession() =>
        _session is { Process.HasExited: false } session
            ? session
            : throw new ModelRuntimeException(ModelRuntimeError.NotReady, "No model is running.");

    private HttpClient CreateClient(Session session)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        client.BaseAddress = session.Address;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.ApiKey);
        return client;
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private sealed record Session(ILlamaServerProcess Process, Uri Address, string ApiKey);
}
