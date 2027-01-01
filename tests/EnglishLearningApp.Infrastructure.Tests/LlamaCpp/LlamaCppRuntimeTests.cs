using System.Net;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Infrastructure.Downloads;
using EnglishLearningApp.Infrastructure.LlamaCpp;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EnglishLearningApp.Infrastructure.Tests.LlamaCpp;

public sealed class LlamaCppRuntimeTests : IDisposable
{
    private static readonly ModelRuntimeConfiguration Configuration = new() { ModelPath = "model.gguf", ContextLength = 4096 };

    private readonly TestDirectory _directory = new();
    private readonly FakeLauncher _launcher = new();
    private readonly LlamaCppRuntime _runtime;
    private int _loadingResponses;
    private bool _neverHealthy;
    private HttpStatusCode _status = HttpStatusCode.OK;
    private string _body = "data: [DONE]\n\n";
    private JsonElement _request;
    private string? _authorization;

    public LlamaCppRuntimeTests()
    {
        var server = Path.Combine(_directory.Path, $"test-{LlamaCppPackages.Version}", "llama-server.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(server)!);
        File.WriteAllText(server, "");

        var http = new StubHttp(RespondAsync);
        var options = new LlamaCppOptions
        {
            Directory = _directory.Path,
            HealthCheckInterval = TimeSpan.FromMilliseconds(5),
            StartupTimeout = TimeSpan.FromSeconds(1)
        };
        var package = new LlamaCppPackage(
            "test", "Test", "", "MIT", RuntimeInformation.ProcessArchitecture, [InferenceBackends.Cpu], []);
        var packages = new LlamaCppPackageManager(
            new FileDownloader(http, new DownloadOptions(), NullLogger<FileDownloader>.Instance), options, NullLogger<LlamaCppPackageManager>.Instance, [package]);
        _runtime = new LlamaCppRuntime(packages, _launcher, http, options, NullLogger<LlamaCppRuntime>.Instance);
    }

    public void Dispose()
    {
        _runtime.Dispose();
        _directory.Dispose();
    }

    [Fact]
    public async Task Start_WaitsUntilModelIsLoaded()
    {
        _loadingResponses = 3;

        await _runtime.StartAsync(Configuration);

        Assert.Equal(0, _loadingResponses);
        Assert.True(await _runtime.IsRunningAsync());
        Assert.Equal("Bearer " + _launcher.ApiKey, _authorization);
        Assert.DoesNotContain(_launcher.ApiKey!, _launcher.Arguments!);
    }

    [Theory]
    [InlineData("ggml_vulkan: ErrorOutOfDeviceMemory", ModelRuntimeError.InsufficientMemory)]
    [InlineData("unable to allocate: failed to allocate buffer", ModelRuntimeError.InsufficientMemory)]
    [InlineData("unknown model architecture", ModelRuntimeError.StartupFailed)]
    public async Task Start_WhenServerExits_ExplainsReason(string output, ModelRuntimeError expected)
    {
        _neverHealthy = true;
        _launcher.ExitImmediatelyWith = output;

        var error = await Assert.ThrowsAsync<ModelRuntimeException>(() => _runtime.StartAsync(Configuration));

        Assert.Equal(expected, error.Error);
        Assert.False(await _runtime.IsRunningAsync());
    }

    [Theory]
    [InlineData(unchecked((int)0xC0000135), "", ModelRuntimeError.MissingDependency, true)]
    [InlineData(1, "unknown model architecture", ModelRuntimeError.StartupFailed, false)]
    [InlineData(1, "failed to allocate buffer", ModelRuntimeError.InsufficientMemory, false)]
    public async Task Start_WhenServerExitsWithCode_ReportsMissingDllOnlyForItsCode(
        int exitCode, string output, ModelRuntimeError expected, bool namesDll)
    {
        _neverHealthy = true;
        _launcher.ExitImmediatelyWith = output;
        _launcher.ExitCode = exitCode;

        var error = await Assert.ThrowsAsync<ModelRuntimeException>(() => _runtime.StartAsync(Configuration));

        Assert.Equal(expected, error.Error);
        Assert.Equal(namesDll, error.Message.Contains("DLL is missing", StringComparison.Ordinal));
        Assert.Equal(namesDll, error.Message.Contains("Visual C++ Redistributable", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Start_AfterTimeLimit_KillsServer()
    {
        _neverHealthy = true;

        var error = await Assert.ThrowsAsync<ModelRuntimeException>(() => _runtime.StartAsync(Configuration));

        Assert.Equal(ModelRuntimeError.StartupFailed, error.Error);
        Assert.True(_launcher.Process!.HasExited);
    }

    [Fact]
    public async Task Start_WhenCanceled_KillsServer()
    {
        _neverHealthy = true;
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _runtime.StartAsync(Configuration, cancellation.Token));

        Assert.True(_launcher.Process!.HasExited);
    }

    [Fact]
    public async Task Start_WithoutPackageForBackend_Fails()
    {
        var error = await Assert.ThrowsAsync<ModelRuntimeException>(
            () => _runtime.StartAsync(Configuration with { Backend = InferenceBackends.Cuda }));

        Assert.Equal(ModelRuntimeError.RuntimeNotInstalled, error.Error);
    }

    [Fact]
    public async Task Stop_KillsServerWithoutCrashEvent()
    {
        var crashed = false;
        _runtime.StoppedUnexpectedly += (_, _) => crashed = true;
        await _runtime.StartAsync(Configuration);

        await _runtime.StopAsync();
        await Task.Delay(50);

        Assert.True(_launcher.Process!.HasExited);
        Assert.False(crashed);
    }

    [Fact]
    public async Task ServerCrash_RaisesEvent()
    {
        var crashed = new TaskCompletionSource();
        _runtime.StoppedUnexpectedly += (_, _) => crashed.SetResult();
        await _runtime.StartAsync(Configuration);

        _launcher.Process!.Exit();

        await crashed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(await _runtime.IsRunningAsync());
    }

    [Fact]
    public async Task Streaming_ReturnsTextParts()
    {
        _body = """
            : comment
            data: {"choices":[{"delta":{"role":"assistant","content":null}}]}

            data: {"choices":[{"delta":{"content":"Привіт"}}]}

            data: {"choices":[{"delta":{"content":", world"}}]}

            data: {"choices":[],"usage":{"completion_tokens":2}}

            data: [DONE]

            """;
        await _runtime.StartAsync(Configuration);

        var parts = await ReadAsync(new ModelRequest { Prompt = "Hi", SystemPrompt = "Be brief", MaxTokens = 50 });

        Assert.Equal(["Привіт", ", world"], parts);
        Assert.True(_request.GetProperty("stream").GetBoolean());
        Assert.Equal(50, _request.GetProperty("max_tokens").GetInt32());
        Assert.Equal(["system", "user"],
            _request.GetProperty("messages").EnumerateArray().Select(message => message.GetProperty("role").GetString()));
    }

    [Theory]
    [InlineData("data: not json\n\n", ModelRuntimeError.InvalidResponse)]
    [InlineData("data: {\"error\":{\"message\":\"bad\"}}\n\n", ModelRuntimeError.InvalidResponse)]
    [InlineData("data: {\"choices\":[{\"delta\":{\"content\":\"a\"}}]}\n\n", ModelRuntimeError.InvalidResponse)]
    public async Task Streaming_WithDamagedOrIncompleteStream_Fails(string body, ModelRuntimeError expected)
    {
        _body = body;
        await _runtime.StartAsync(Configuration);

        var error = await Assert.ThrowsAsync<ModelRuntimeException>(() => ReadAsync(new ModelRequest()));

        Assert.Equal(expected, error.Error);
    }

    [Fact]
    public async Task Streaming_WhenServerDies_ReportsCrash()
    {
        _body = "data: {\"choices\":[{\"delta\":{\"content\":\"a\"}}]}\n\n";
        await _runtime.StartAsync(Configuration);

        var error = await Assert.ThrowsAsync<ModelRuntimeException>(async () =>
        {
            await foreach (var _ in _runtime.GenerateStreamingAsync(new ModelRequest()))
            {
                _launcher.Process!.Exit();
            }
        });

        Assert.Equal(ModelRuntimeError.Crashed, error.Error);
    }

    [Fact]
    public async Task Generate_ReturnsTextAndTokenCount()
    {
        _body = """{"choices":[{"message":{"content":"Hello"}}],"usage":{"completion_tokens":7}}""";
        await _runtime.StartAsync(Configuration);

        var response = await _runtime.GenerateAsync(new ModelRequest { Prompt = "Hi" });

        Assert.Equal("Hello", response.Text);
        Assert.Equal(7, response.TokensGenerated);
    }

    [Fact]
    public async Task Generate_WithSchema_RequestsStructuredResponse()
    {
        _body = """{"choices":[{"message":{"content":"{}"}}]}""";
        await _runtime.StartAsync(Configuration);

        await _runtime.GenerateAsync(new ModelRequest { Prompt = "Hi" });
        Assert.False(_request.TryGetProperty("response_format", out _));
        await _runtime.GenerateAsync(new ModelRequest { Prompt = "Hi", JsonSchema = """{"type":"object"}""" });

        var format = _request.GetProperty("response_format");
        Assert.Equal("json_schema", format.GetProperty("type").GetString());
        Assert.Equal("object", format.GetProperty("json_schema").GetProperty("schema").GetProperty("type").GetString());
    }

    [Fact]
    public async Task Generate_WithLongPrompt_ReportsContextLimit()
    {
        _status = HttpStatusCode.BadRequest;
        _body = """{"error":{"code":400,"type":"exceed_context_size_error","message":"too long"}}""";
        await _runtime.StartAsync(Configuration);

        var error = await Assert.ThrowsAsync<ModelRuntimeException>(() => _runtime.GenerateAsync(new ModelRequest()));

        Assert.Equal(ModelRuntimeError.ContextTooLong, error.Error);
    }

    [Fact]
    public async Task Generate_WithoutModel_Fails()
    {
        var error = await Assert.ThrowsAsync<ModelRuntimeException>(() => _runtime.GenerateAsync(new ModelRequest()));

        Assert.Equal(ModelRuntimeError.NotReady, error.Error);
    }

    [Theory]
    [InlineData(0, "0", true)]
    [InlineData(20, "20", false)]
    [InlineData(ModelRuntimeConfiguration.AutomaticGpuLayers, "auto", false)]
    public void Arguments_MapGpuLayers(int layers, string expected, bool disablesDevices)
    {
        var arguments = LlamaServerArguments.Build(Configuration with { GpuLayers = layers, ThreadCount = 6 }, 5000).ToList();

        string ValueOf(string name) => arguments[arguments.IndexOf(name) + 1];
        Assert.Equal(expected, ValueOf("--gpu-layers"));
        Assert.Equal(disablesDevices, arguments.Contains("--device"));
        Assert.Equal("127.0.0.1", ValueOf("--host"));
        Assert.Equal("5000", ValueOf("--port"));
        Assert.Equal("4096", ValueOf("--ctx-size"));
        Assert.Equal("6", ValueOf("--threads"));
    }

    private async Task<List<string>> ReadAsync(ModelRequest request)
    {
        var parts = new List<string>();
        await foreach (var part in _runtime.GenerateStreamingAsync(request))
        {
            parts.Add(part);
        }

        return parts;
    }

    private async Task<HttpResponseMessage> RespondAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        _authorization = request.Headers.Authorization?.ToString();
        if (request.RequestUri!.AbsolutePath == "/health")
        {
            var isLoading = _neverHealthy || _loadingResponses > 0;
            _loadingResponses = Math.Max(0, _loadingResponses - 1);
            return new HttpResponseMessage(isLoading ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK);
        }

        _request = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
        return new HttpResponseMessage(_status) { Content = new StringContent(_body) };
    }

    private sealed class FakeLauncher : ILlamaServerLauncher
    {
        public FakeProcess? Process { get; private set; }
        public IReadOnlyList<string>? Arguments { get; private set; }
        public string? ApiKey { get; private set; }
        public string? ExitImmediatelyWith { get; set; }
        public int? ExitCode { get; set; }

        public ILlamaServerProcess Launch(string serverPath, IReadOnlyList<string> arguments, string apiKey)
        {
            Arguments = arguments;
            ApiKey = apiKey;
            Process = new FakeProcess(ExitImmediatelyWith) { ExitCode = ExitCode };
            if (ExitImmediatelyWith is not null)
            {
                Process.Exit();
            }

            return Process;
        }
    }

    private sealed class FakeProcess(string? output) : ILlamaServerProcess
    {
        private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool HasExited => _exited.Task.IsCompleted;
        public Task Exited => _exited.Task;
        public int? ExitCode { get; init; }
        public IReadOnlyList<string> RecentOutput { get; } = output is null ? [] : [output];

        public void Exit() => _exited.TrySetResult();

        public Task KillAsync()
        {
            Exit();
            return Task.CompletedTask;
        }

        public void Dispose()
        {
        }
    }
}
