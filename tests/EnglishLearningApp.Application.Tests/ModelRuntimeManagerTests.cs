using System.Runtime.CompilerServices;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace EnglishLearningApp.Application.Tests;

public class ModelRuntimeManagerTests
{
    private const string ModelId = "model";
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private readonly FakeRuntime _runtime = new();
    private readonly List<RuntimeState> _states = [];
    private string[] _installedBackends = [InferenceBackends.Vulkan, InferenceBackends.Cpu];
    private ModelRecommendation _recommendation = CreateRecommendation(ModelPlacement.Gpu, InferenceBackends.Vulkan);
    private HardwareProfile? _recommendationProfile;
    private bool _useCpuOnly;
    private Exception? _settingsFailure;

    [Fact]
    public async Task Start_LoadsModelAndReportsStates()
    {
        var manager = CreateManager();

        await manager.StartAsync(ModelId);

        Assert.Equal([RuntimeState.Initializing, RuntimeState.LoadingModel, RuntimeState.Ready], _states);
        Assert.Equal("Model", manager.Status.ModelName);
        Assert.Equal(InferenceBackends.Vulkan, _runtime.Configuration!.Backend);
        Assert.Equal(ModelRuntimeConfiguration.AutomaticGpuLayers, _runtime.Configuration.GpuLayers);
        Assert.Equal(8192, _runtime.Configuration.ContextLength);
        Assert.Equal(8, _runtime.Configuration.ThreadCount);
    }

    [Fact]
    public async Task Start_OnCpu_DisablesGpuLayers()
    {
        _recommendation = CreateRecommendation(ModelPlacement.Cpu, InferenceBackends.Cpu);

        await CreateManager().StartAsync(ModelId);

        Assert.Equal(0, _runtime.Configuration!.GpuLayers);
    }

    [Fact]
    public async Task Start_ConsidersOnlyInstalledBackends()
    {
        // The hardware supports CUDA, but only the Vulkan package is installed.
        await CreateManager().StartAsync(ModelId);

        Assert.Equal([InferenceBackends.Vulkan, InferenceBackends.Cpu], _recommendationProfile!.AvailableBackends);
    }

    [Fact]
    public async Task Start_WithoutPackage_Fails()
    {
        _installedBackends = [];

        await AssertStartFailsAsync(ModelId, ModelRuntimeError.RuntimeNotInstalled);
    }

    [Fact]
    public async Task Start_UnknownModel_Fails() =>
        await AssertStartFailsAsync("other", ModelRuntimeError.ModelNotInstalled);

    [Fact]
    public async Task Start_WithoutMemory_DoesNotStartRuntime()
    {
        _recommendation = _recommendation with { Compatibility = ModelCompatibility.Incompatible };

        await AssertStartFailsAsync(ModelId, ModelRuntimeError.InsufficientMemory);

        Assert.Null(_runtime.Configuration);
    }

    [Fact]
    public async Task Start_WhileLoading_IsRejectedAndFirstStartContinues()
    {
        var manager = CreateManager();
        _runtime.StartGate = new TaskCompletionSource();
        var first = manager.StartAsync(ModelId);
        await _runtime.Started.Task.WaitAsync(Limit);

        var error = await Assert.ThrowsAsync<ModelRuntimeException>(() => manager.StartAsync(ModelId));

        Assert.Equal(ModelRuntimeError.Busy, error.Error);
        Assert.Equal(RuntimeState.LoadingModel, manager.Status.State);
        _runtime.StartGate.SetResult();
        await first;
        Assert.Equal(RuntimeState.Ready, manager.Status.State);
    }

    [Fact]
    public async Task Stop_WhileLoading_CancelsStart()
    {
        var manager = CreateManager();
        _runtime.StartGate = new TaskCompletionSource();
        var start = manager.StartAsync(ModelId);
        await _runtime.Started.Task.WaitAsync(Limit);

        await manager.StopAsync().WaitAsync(Limit);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => start);
        Assert.Equal(RuntimeState.NotInitialized, manager.Status.State);
        Assert.False(_runtime.IsRunning);
    }

    [Fact]
    public async Task Start_WhenModelRuns_StopsItFirst()
    {
        var manager = CreateManager();
        await manager.StartAsync(ModelId);
        var stops = _runtime.StopCount;

        await manager.StartAsync(ModelId);

        Assert.Equal(stops + 1, _runtime.StopCount);
        Assert.Equal(RuntimeState.Ready, manager.Status.State);
    }

    [Fact]
    public async Task Generate_StreamsTextAndReturnsToReady()
    {
        var manager = CreateManager();
        await manager.StartAsync(ModelId);
        _states.Clear();

        Assert.Equal("ab", await ReadAsync(manager));

        Assert.Equal([RuntimeState.Generating, RuntimeState.Ready], _states);
    }

    [Fact]
    public async Task Generate_WithoutModel_IsRejected()
    {
        var error = await Assert.ThrowsAsync<ModelRuntimeException>(() => ReadAsync(CreateManager()));

        Assert.Equal(ModelRuntimeError.NotReady, error.Error);
    }

    [Fact]
    public async Task Generate_WhenReaderLeavesEarly_ReleasesRuntime()
    {
        var manager = CreateManager();
        await manager.StartAsync(ModelId);

        await foreach (var _ in manager.GenerateStreamingAsync(new ModelRequest()))
        {
            break;
        }

        Assert.Equal(RuntimeState.Ready, manager.Status.State);
        Assert.Equal("ab", await ReadAsync(manager));
    }

    [Fact]
    public async Task Stop_WhileGenerating_CancelsGeneration()
    {
        var manager = CreateManager();
        await manager.StartAsync(ModelId);
        _runtime.GenerationBlocks = true;
        var generation = ReadAsync(manager);
        await _runtime.Generating.Task.WaitAsync(Limit);

        await manager.StopAsync().WaitAsync(Limit);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => generation);
        Assert.Equal(RuntimeState.NotInitialized, manager.Status.State);
    }

    [Fact]
    public async Task CrashWhileIdle_ReportsErrorAndAllowsRestart()
    {
        var manager = CreateManager();
        await manager.StartAsync(ModelId);

        _runtime.Crash();

        Assert.Equal(RuntimeState.Error, manager.Status.State);
        Assert.Equal(ModelRuntimeError.Crashed, manager.Status.Error);
        await manager.StartAsync(ModelId);
        Assert.Equal(RuntimeState.Ready, manager.Status.State);
        Assert.Null(manager.Status.Error);
    }

    [Fact]
    public async Task CrashWhileGenerating_ReportsError()
    {
        var manager = CreateManager();
        await manager.StartAsync(ModelId);
        _runtime.CrashesDuringGeneration = true;

        await Assert.ThrowsAsync<ModelRuntimeException>(() => ReadAsync(manager));

        Assert.Equal(RuntimeState.Error, manager.Status.State);
    }

    [Theory]
    [InlineData(InferenceBackends.Cuda)]
    [InlineData(InferenceBackends.Vulkan)]
    public async Task Start_UseCpuOnly_UsesCpuWithoutGpuLayers(string gpuBackend)
    {
        _useCpuOnly = true;
        _installedBackends = [gpuBackend, InferenceBackends.Cpu];

        await CreateManager().StartAsync(ModelId);

        Assert.Equal([InferenceBackends.Cpu], _recommendationProfile!.AvailableBackends);
        Assert.Equal(InferenceBackends.Cpu, _runtime.Configuration!.Backend);
        Assert.Equal(0, _runtime.Configuration.GpuLayers);
    }

    [Fact]
    public async Task Start_UseCpuOnlyWithoutCpuPackage_Fails()
    {
        _useCpuOnly = true;
        _installedBackends = [InferenceBackends.Vulkan];

        await AssertStartFailsAsync(ModelId, ModelRuntimeError.RuntimeNotInstalled);

        Assert.Null(_runtime.Configuration);
    }

    [Fact]
    public async Task Start_WhenSettingsFail_UsesDefaultBackends()
    {
        _useCpuOnly = true;
        _settingsFailure = new StorageException(StorageError.OperationFailed, "Failed.");
        var manager = CreateManager();

        await manager.StartAsync(ModelId);

        Assert.Equal(RuntimeState.Ready, manager.Status.State);
        Assert.Equal(InferenceBackends.Vulkan, _runtime.Configuration!.Backend);
    }

    [Fact]
    public async Task Start_ReadsUseCpuOnlyEachTime()
    {
        var manager = CreateManager();
        await manager.StartAsync(ModelId);
        Assert.Equal(InferenceBackends.Vulkan, _runtime.Configuration!.Backend);

        _useCpuOnly = true;
        await manager.StartAsync(ModelId);

        Assert.Equal(InferenceBackends.Cpu, _runtime.Configuration!.Backend);
    }

    private async Task AssertStartFailsAsync(string modelId, ModelRuntimeError expected)
    {
        var manager = CreateManager();

        var error = await Assert.ThrowsAsync<ModelRuntimeException>(() => manager.StartAsync(modelId));

        Assert.Equal(expected, error.Error);
        Assert.Equal(RuntimeState.Error, manager.Status.State);
        Assert.Equal(expected, manager.Status.Error);
    }

    private static async Task<string> ReadAsync(ModelRuntimeManager manager)
    {
        var text = string.Empty;
        await foreach (var part in manager.GenerateStreamingAsync(new ModelRequest { Prompt = "Hi" }))
        {
            text += part;
        }

        return text;
    }

    private ModelRuntimeManager CreateManager()
    {
        var packages = new Mock<IRuntimePackageManager>();
        packages.Setup(mock => mock.GetPackagesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
        [
            new RuntimePackage
            {
                PackageId = "package", DisplayName = "Package", Version = "1",
                Backends = _installedBackends, IsInstalled = _installedBackends.Length > 0
            },
            new RuntimePackage
            {
                PackageId = "cuda", DisplayName = "CUDA", Version = "1",
                Backends = [InferenceBackends.Cuda], IsInstalled = false
            }
        ]);

        var models = new Mock<IModelManager>();
        models.Setup(mock => mock.GetInstalledModelsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            [new LocalModel { ModelId = ModelId, DisplayName = "Model", FilePath = "model.gguf", Metadata = _recommendation.Model }]);

        var hardware = new Mock<IHardwareAnalyzer>();
        hardware.Setup(mock => mock.RefreshAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new HardwareProfile
        {
            CpuCoreCount = 8,
            AvailableBackends = [InferenceBackends.Cuda, InferenceBackends.Vulkan, InferenceBackends.Cpu]
        });

        var engine = new Mock<IModelRecommendationEngine>();
        engine.Setup(mock => mock.GetRecommendationsAsync(It.IsAny<HardwareProfile>(), It.IsAny<CancellationToken>()))
            .Callback((HardwareProfile profile, CancellationToken _) => _recommendationProfile = profile)
            .ReturnsAsync(() => _recommendationProfile!.AvailableBackends is [InferenceBackends.Cpu]
                ? [CreateRecommendation(ModelPlacement.Cpu, InferenceBackends.Cpu)]
                : [_recommendation]);

        var settings = new Mock<ISettingsStore>();
        settings.Setup(mock => mock.GetUserSettingsAsync(It.IsAny<CancellationToken>()))
            .Returns(() => _settingsFailure is null
                ? Task.FromResult(new UserSettings { UseCpuOnly = _useCpuOnly })
                : Task.FromException<UserSettings>(_settingsFailure));

        var manager = new ModelRuntimeManager(
            _runtime, packages.Object, models.Object, hardware.Object, engine.Object, settings.Object,
            NullLogger<ModelRuntimeManager>.Instance);
        manager.StatusChanged += (_, status) => _states.Add(status.State);
        return manager;
    }

    private static ModelRecommendation CreateRecommendation(ModelPlacement placement, string backend) => new()
    {
        Model = new ModelMetadata { ModelId = ModelId, RecommendedContextLength = 8192 },
        Compatibility = ModelCompatibility.Compatible,
        Placement = placement,
        Backend = backend
    };

    private sealed class FakeRuntime : ILocalModelRuntime
    {
        public event EventHandler? StoppedUnexpectedly;

        public ModelRuntimeConfiguration? Configuration { get; private set; }
        public bool IsRunning { get; private set; }
        public int StopCount { get; private set; }
        public TaskCompletionSource? StartGate { get; set; }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Generating { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool GenerationBlocks { get; set; }
        public bool CrashesDuringGeneration { get; set; }

        public async Task StartAsync(ModelRuntimeConfiguration configuration, CancellationToken cancellationToken = default)
        {
            Configuration = configuration;
            Started.TrySetResult();
            if (StartGate is not null)
            {
                await StartGate.Task.WaitAsync(cancellationToken);
            }

            IsRunning = true;
        }

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            StopCount++;
            IsRunning = false;
            return Task.CompletedTask;
        }

        public Task<ModelResponse> GenerateAsync(ModelRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ModelResponse { Text = "ab" });

        public async IAsyncEnumerable<string> GenerateStreamingAsync(
            ModelRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            yield return "a";
            Generating.TrySetResult();
            if (GenerationBlocks)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            if (CrashesDuringGeneration)
            {
                Crash();
                throw new ModelRuntimeException(ModelRuntimeError.Crashed, "Crashed.");
            }

            yield return "b";
        }

        public Task<bool> IsRunningAsync(CancellationToken cancellationToken = default) => Task.FromResult(IsRunning);

        public void Crash()
        {
            IsRunning = false;
            StoppedUnexpectedly?.Invoke(this, EventArgs.Empty);
        }
    }
}
