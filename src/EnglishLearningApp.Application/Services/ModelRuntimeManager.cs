using System.Runtime.CompilerServices;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Application.Services;

public sealed class ModelRuntimeManager : IModelRuntimeManager
{
    private readonly ILocalModelRuntime _runtime;
    private readonly IRuntimePackageManager _packageManager;
    private readonly IModelManager _modelManager;
    private readonly IHardwareAnalyzer _hardwareAnalyzer;
    private readonly IModelRecommendationEngine _recommendationEngine;
    private readonly ISettingsStore _settingsStore;
    private readonly ILogger<ModelRuntimeManager> _logger;

    // Held by the one running operation: start, generate or stop.
    private readonly SemaphoreSlim _operationGate = new(1, 1);
    private readonly Lock _sync = new();
    private CancellationTokenSource? _operationCancellation;
    private int _pendingStops;
    private RuntimeStatus _status = new(RuntimeState.NotInitialized);

    public ModelRuntimeManager(
        ILocalModelRuntime runtime,
        IRuntimePackageManager packageManager,
        IModelManager modelManager,
        IHardwareAnalyzer hardwareAnalyzer,
        IModelRecommendationEngine recommendationEngine,
        ISettingsStore settingsStore,
        ILogger<ModelRuntimeManager> logger)
    {
        _runtime = runtime;
        _packageManager = packageManager;
        _modelManager = modelManager;
        _hardwareAnalyzer = hardwareAnalyzer;
        _recommendationEngine = recommendationEngine;
        _settingsStore = settingsStore;
        _logger = logger;
        _runtime.StoppedUnexpectedly += OnRuntimeStoppedUnexpectedly;
    }

    public event EventHandler<RuntimeStatus>? StatusChanged;

    public RuntimeStatus Status
    {
        get
        {
            lock (_sync)
            {
                return _status;
            }
        }
    }

    public async Task StartAsync(string modelId, CancellationToken cancellationToken = default)
    {
        using var operation = BeginOperation(cancellationToken);
        try
        {
            SetStatus(new RuntimeStatus(RuntimeState.Initializing) { ModelId = modelId });

            // The loaded model uses memory that the next model needs.
            await _runtime.StopAsync(operation.Token).ConfigureAwait(false);

            var (model, configuration) = await PrepareAsync(modelId, operation.Token).ConfigureAwait(false);
            var status = new RuntimeStatus(RuntimeState.LoadingModel)
            {
                ModelId = modelId,
                ModelName = model.DisplayName,
                Backend = configuration.Backend
            };
            SetStatus(status);

            await _runtime.StartAsync(configuration, operation.Token).ConfigureAwait(false);
            SetStatus(status with { State = RuntimeState.Ready });
        }
        catch (OperationCanceledException)
        {
            SetStatus(new RuntimeStatus(RuntimeState.NotInitialized));
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Model {ModelId} could not start", modelId);
            SetError((exception as ModelRuntimeException)?.Error ?? ModelRuntimeError.StartupFailed);
            throw;
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        // The counter rejects new operations while this call waits for the current one.
        Interlocked.Increment(ref _pendingStops);
        try
        {
            lock (_sync)
            {
                _operationCancellation?.Cancel();
            }

            await _operationGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                SetStatus(Status with { State = RuntimeState.Stopping, Error = null });
                await _runtime.StopAsync(cancellationToken).ConfigureAwait(false);
                SetStatus(new RuntimeStatus(RuntimeState.NotInitialized));
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "The runtime could not stop");
                SetError(ModelRuntimeError.Crashed);
                throw;
            }
            finally
            {
                _operationGate.Release();
            }
        }
        finally
        {
            Interlocked.Decrement(ref _pendingStops);
        }
    }

    public async Task<ModelResponse> GenerateAsync(ModelRequest request, CancellationToken cancellationToken = default)
    {
        using var operation = BeginGeneration(cancellationToken);
        try
        {
            return await _runtime.GenerateAsync(request, operation.Token).ConfigureAwait(false);
        }
        finally
        {
            await EndGenerationAsync().ConfigureAwait(false);
        }
    }

    public async IAsyncEnumerable<string> GenerateStreamingAsync(
        ModelRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var operation = BeginGeneration(cancellationToken);
        try
        {
            await foreach (var text in _runtime.GenerateStreamingAsync(request, operation.Token).ConfigureAwait(false))
            {
                yield return text;
            }
        }
        finally
        {
            await EndGenerationAsync().ConfigureAwait(false);
        }
    }

    private async Task<(LocalModel Model, ModelRuntimeConfiguration Configuration)> PrepareAsync(
        string modelId, CancellationToken cancellationToken)
    {
        var installedModels = await _modelManager.GetInstalledModelsAsync(cancellationToken).ConfigureAwait(false);
        var model = installedModels.FirstOrDefault(item => item.ModelId == modelId && item.Metadata is not null)
            ?? throw new ModelRuntimeException(ModelRuntimeError.ModelNotInstalled, $"{modelId} is not installed.");

        var packages = await _packageManager.GetPackagesAsync(cancellationToken).ConfigureAwait(false);
        var useCpuOnly = await ReadUseCpuOnlyAsync(cancellationToken).ConfigureAwait(false);
        var installedBackends = BackendRule
            .Apply(packages.Where(package => package.IsInstalled).SelectMany(package => package.Backends), useCpuOnly)
            .ToHashSet();

        if (installedBackends.Count == 0)
        {
            throw new ModelRuntimeException(
                ModelRuntimeError.RuntimeNotInstalled, "No installed runtime package has a usable backend.");
        }

        // The recommendation must use only the backends that can start now.
        var profile = await _hardwareAnalyzer.RefreshAsync(cancellationToken).ConfigureAwait(false);
        profile = profile with
        {
            AvailableBackends = profile.AvailableBackends.Where(installedBackends.Contains).ToList()
        };
        var recommendations = await _recommendationEngine
            .GetRecommendationsAsync(profile, cancellationToken).ConfigureAwait(false);
        var recommendation = recommendations.First(item => item.Model.ModelId == modelId);
        if (!recommendation.IsCompatible)
        {
            throw new ModelRuntimeException(ModelRuntimeError.InsufficientMemory, recommendation.Reason);
        }

        return (model, new ModelRuntimeConfiguration
        {
            ModelPath = model.FilePath,
            ContextLength = recommendation.Model.RecommendedContextLength,
            GpuLayers = recommendation.Placement == ModelPlacement.Cpu
                ? 0
                : ModelRuntimeConfiguration.AutomaticGpuLayers,
            ThreadCount = Math.Max(1, profile.CpuCoreCount),
            Backend = recommendation.Backend
        });
    }

    private async Task<bool> ReadUseCpuOnlyAsync(CancellationToken cancellationToken)
    {
        try
        {
            var settings = await _settingsStore.GetUserSettingsAsync(cancellationToken).ConfigureAwait(false);
            return settings.UseCpuOnly;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A database failure must not block the model.
            _logger.LogError(exception, "The settings could not be read, so the default backend selection applies");
            return new UserSettings().UseCpuOnly;
        }
    }

    private Operation BeginGeneration(CancellationToken cancellationToken)
    {
        var operation = BeginOperation(cancellationToken);
        var status = Status;
        if (status.State != RuntimeState.Ready)
        {
            operation.Dispose();
            throw new ModelRuntimeException(ModelRuntimeError.NotReady, "No model is loaded.");
        }

        SetStatus(status with { State = RuntimeState.Generating });
        return operation;
    }

    private async Task EndGenerationAsync()
    {
        if (await _runtime.IsRunningAsync(CancellationToken.None).ConfigureAwait(false))
        {
            SetStatus(Status with { State = RuntimeState.Ready });
        }
        else
        {
            SetError(ModelRuntimeError.Crashed);
        }
    }

    private Operation BeginOperation(CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _pendingStops) > 0 || !_operationGate.Wait(0, CancellationToken.None))
        {
            throw new ModelRuntimeException(ModelRuntimeError.Busy, "Another runtime operation is running.");
        }

        var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lock (_sync)
        {
            _operationCancellation = cancellation;
        }

        // A stop request can arrive between the check above and this point.
        if (Volatile.Read(ref _pendingStops) > 0)
        {
            cancellation.Cancel();
        }

        return new Operation(this, cancellation);
    }

    private void EndOperation(CancellationTokenSource cancellation)
    {
        lock (_sync)
        {
            _operationCancellation = null;
        }

        cancellation.Dispose();
        _operationGate.Release();
    }

    private void OnRuntimeStoppedUnexpectedly(object? sender, EventArgs e)
    {
        // During an operation the operation itself reports the failure.
        if (Status.State == RuntimeState.Ready)
        {
            SetError(ModelRuntimeError.Crashed);
        }
    }

    private void SetError(ModelRuntimeError error) =>
        SetStatus(Status with { State = RuntimeState.Error, Error = error });

    private void SetStatus(RuntimeStatus status)
    {
        lock (_sync)
        {
            _status = status;
        }

        _logger.LogInformation("Runtime state: {State}, model: {ModelId}", status.State, status.ModelId);
        StatusChanged?.Invoke(this, status);
    }

    private sealed class Operation(ModelRuntimeManager owner, CancellationTokenSource cancellation) : IDisposable
    {
        public CancellationToken Token { get; } = cancellation.Token;

        public void Dispose() => owner.EndOperation(cancellation);
    }
}
