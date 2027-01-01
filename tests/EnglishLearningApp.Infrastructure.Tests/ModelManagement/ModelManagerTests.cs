using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Infrastructure.ModelManagement;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EnglishLearningApp.Infrastructure.Tests.ModelManagement;

public sealed class ModelManagerTests : IDisposable
{
    private static readonly byte[] Content = [.. "GGUF"u8, .. Enumerable.Range(0, 5000).Select(i => (byte)i)];

    private static readonly ModelMetadata Model = new()
    {
        ModelId = "test-model",
        DisplayName = "Test",
        GgufFileName = "test.gguf",
        DownloadSizeBytes = Content.Length,
        Sha256 = Convert.ToHexString(SHA256.HashData(Content)),
        DownloadUrl = "https://huggingface.co/owner/repo/resolve/main/test.gguf"
    };

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "ela-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeServer _server = new();
    private readonly RecordingProgress _progress = new();
    private long _freeDiskBytes = long.MaxValue;

    private string FinalPath => Path.Combine(_directory, "test.gguf");
    private string PartialPath => FinalPath + ".partial";

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public async Task Download_InstallsVerifiedFile()
    {
        var manager = CreateManager();

        await manager.DownloadModelAsync(Model, _progress);

        Assert.Equal(Content, await File.ReadAllBytesAsync(FinalPath));
        Assert.False(File.Exists(PartialPath));
        var installed = Assert.Single(await manager.GetInstalledModelsAsync());
        Assert.Equal("test-model", installed.ModelId);
        Assert.Same(Model, installed.Metadata);
        Assert.True(_progress.Reports[^1].IsVerifying);
        Assert.Equal(100, _progress.Reports[^1].ProgressPercentage);
    }

    [Fact]
    public async Task Download_WhenInstalled_DoesNotContactServer()
    {
        var manager = CreateManager();
        await manager.DownloadModelAsync(Model, _progress);

        await manager.DownloadModelAsync(Model, _progress);

        Assert.Equal(1, _server.RequestCount);
    }

    [Fact]
    public async Task Download_ContinuesPartialFile()
    {
        await WritePartialAsync(Content[..1000]);

        await CreateManager().DownloadModelAsync(Model, _progress);

        Assert.Equal(1000, _server.LastRangeStart);
        Assert.Equal(1000, _progress.Reports[0].DownloadedBytes);
        Assert.Equal(Content, await File.ReadAllBytesAsync(FinalPath));
    }

    [Fact]
    public async Task Download_WhenServerIgnoresRange_StartsAgain()
    {
        await WritePartialAsync(Content[..1000]);
        _server.SupportsRange = false;

        await CreateManager().DownloadModelAsync(Model, _progress);

        Assert.Equal(Content, await File.ReadAllBytesAsync(FinalPath));
    }

    [Fact]
    public async Task Download_WhenPartialIsComplete_OnlyVerifies()
    {
        await WritePartialAsync(Content);

        await CreateManager().DownloadModelAsync(Model, _progress);

        Assert.Equal(0, _server.RequestCount);
        Assert.True(File.Exists(FinalPath));
    }

    [Fact]
    public async Task Download_WithWrongChecksum_DeletesFile()
    {
        _server.Body = [.. Content[..^1], 0xAA];

        await AssertFailsAsync(ModelManagementError.InvalidModelFile, Model);

        Assert.False(File.Exists(FinalPath));
        Assert.False(File.Exists(PartialPath));
    }

    [Fact]
    public async Task Download_WhenConnectionCloses_KeepsPartialFile()
    {
        _server.Body = Content[..2000];

        await AssertFailsAsync(ModelManagementError.DownloadInterrupted, Model);

        Assert.Equal(2000, new FileInfo(PartialPath).Length);
        Assert.Empty(await CreateManager().GetInstalledModelsAsync());
    }

    [Fact]
    public async Task Download_WhenServerStalls_FailsAsInterrupted()
    {
        _server.StallAfterBody = true;
        _server.Body = Content[..2000];

        await AssertFailsAsync(
            ModelManagementError.DownloadInterrupted, Model, CreateManager(stallTimeout: TimeSpan.FromMilliseconds(200)));
    }

    [Fact]
    public async Task Download_WhenCanceled_KeepsPartialFileAndCanContinue()
    {
        _server.StallAfterBody = true;
        _server.Body = Content[..2000];
        var manager = CreateManager();
        using var cancellation = new CancellationTokenSource();

        var download = manager.DownloadModelAsync(Model, _progress, cancellation.Token);
        await _server.BodySent.Task.WaitAsync(TimeSpan.FromSeconds(10));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => download);

        Assert.Equal(2000, new FileInfo(PartialPath).Length);
        _server.StallAfterBody = false;
        _server.Body = Content;
        await manager.DownloadModelAsync(Model, _progress);
        Assert.Equal(2000, _server.LastRangeStart);
        Assert.Equal(Content, await File.ReadAllBytesAsync(FinalPath));
    }

    [Fact]
    public async Task Download_WhileSameModelDownloads_IsRejected()
    {
        _server.StallAfterBody = true;
        _server.Body = Content[..2000];
        var manager = CreateManager();
        using var cancellation = new CancellationTokenSource();
        var first = manager.DownloadModelAsync(Model, _progress, cancellation.Token);

        await AssertFailsAsync(ModelManagementError.AlreadyDownloading, Model, manager);

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
    }

    [Fact]
    public async Task Download_WithoutDiskSpace_DoesNotContactServer()
    {
        _freeDiskBytes = Content.Length;

        await AssertFailsAsync(ModelManagementError.InsufficientDiskSpace, Model);

        Assert.Equal(0, _server.RequestCount);
    }

    [Theory]
    [InlineData("http://huggingface.co/a/test.gguf", "test.gguf")]
    [InlineData("https://example.com/a/test.gguf", "test.gguf")]
    [InlineData("https://huggingface.co/a/setup.exe", "test.gguf")]
    [InlineData("https://huggingface.co/a/test.gguf", "setup.exe")]
    [InlineData("https://huggingface.co/a/test.gguf", @"..\test.gguf")]
    public async Task Download_FromUntrustedSource_IsRejected(string url, string fileName)
    {
        await AssertFailsAsync(
            ModelManagementError.UntrustedSource, Model with { DownloadUrl = url, GgufFileName = fileName });

        Assert.Equal(0, _server.RequestCount);
    }

    [Fact]
    public async Task Download_WhenServerFails_IsInterrupted()
    {
        _server.Status = HttpStatusCode.ServiceUnavailable;

        await AssertFailsAsync(ModelManagementError.DownloadInterrupted, Model);
    }

    [Fact]
    public async Task Delete_RemovesOnlyInstalledModel()
    {
        var manager = CreateManager();
        await manager.DownloadModelAsync(Model, _progress);

        await manager.DeleteModelAsync("test-model");

        Assert.False(await manager.IsModelInstalledAsync("test-model"));
        var error = await Assert.ThrowsAsync<ModelManagementException>(() => manager.DeleteModelAsync(@"..\other"));
        Assert.Equal(ModelManagementError.ModelNotFound, error.Error);
    }

    [Fact]
    public async Task Validate_RejectsFileThatIsNotGguf()
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "custom.gguf");
        await File.WriteAllTextAsync(path, "MZ not a model");

        var error = await Assert.ThrowsAsync<ModelManagementException>(() => CreateManager().ValidateModelAsync(path));

        Assert.Equal(ModelManagementError.InvalidModelFile, error.Error);
    }

    private async Task AssertFailsAsync(ModelManagementError expected, ModelMetadata model, ModelManager? manager = null)
    {
        var error = await Assert.ThrowsAsync<ModelManagementException>(
            () => (manager ?? CreateManager()).DownloadModelAsync(model, _progress));
        Assert.Equal(expected, error.Error);
    }

    private async Task WritePartialAsync(byte[] bytes)
    {
        Directory.CreateDirectory(_directory);
        await File.WriteAllBytesAsync(PartialPath, bytes);
    }

    private ModelManager CreateManager(TimeSpan? stallTimeout = null)
    {
        var options = new ModelStorageOptions
        {
            Directory = _directory,
            StallTimeout = stallTimeout ?? TimeSpan.FromSeconds(30),
            GetFreeDiskBytes = _ => _freeDiskBytes
        };
        return new ModelManager(
            new Catalog(), new ModelDownloader(_server, options), options, NullLogger<ModelManager>.Instance);
    }

    private sealed class Catalog : IModelCatalog
    {
        public Task<IReadOnlyList<ModelMetadata>> GetModelsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ModelMetadata>>([Model]);
    }

    private sealed class RecordingProgress : IProgress<DownloadProgress>
    {
        public List<DownloadProgress> Reports { get; } = [];

        public void Report(DownloadProgress value) => Reports.Add(value);
    }

    private sealed class FakeServer : HttpMessageHandler, IHttpClientFactory
    {
        public byte[] Body { get; set; } = Content;
        public bool SupportsRange { get; set; } = true;
        public bool StallAfterBody { get; set; }
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public int RequestCount { get; private set; }
        public long? LastRangeStart { get; private set; }
        public TaskCompletionSource BodySent { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            LastRangeStart = request.Headers.Range?.Ranges.Single().From;
            var from = SupportsRange ? (int)(LastRangeStart ?? 0) : 0;
            var content = new StreamContent(new BodyStream(Body[from..], StallAfterBody, BodySent));
            if (from > 0)
            {
                content.Headers.ContentRange = new ContentRangeHeaderValue(from, Body.Length - 1, Body.Length);
            }

            return Task.FromResult(new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : Status)
            {
                Content = content
            });
        }
    }

    /// <summary>Returns the body, then ends or waits until the read is canceled.</summary>
    private sealed class BodyStream(byte[] body, bool stall, TaskCompletionSource sent) : MemoryStream(body)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var count = await base.ReadAsync(buffer, cancellationToken);
            if (count == 0)
            {
                sent.TrySetResult();
                if (stall)
                {
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                }
            }

            return count;
        }
    }
}
