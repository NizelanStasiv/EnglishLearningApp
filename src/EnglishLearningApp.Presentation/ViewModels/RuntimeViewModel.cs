using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>AI engine packages, runtime state and a test conversation. Create it on the UI thread.</summary>
public partial class RuntimeViewModel : ObservableObject
{
    private readonly IRuntimePackageManager _packageManager;
    private readonly IModelRuntimeManager _runtimeManager;
    private readonly IDialogService _dialogService;
    private readonly ISettingsStore _settingsStore;
    private readonly SerialTaskQueue _saveQueue;
    private readonly ILogger<RuntimeViewModel> _logger;
    private volatile ModelChoice _storedChoice = new(null, null); // The last choice that was saved.
    private int _choiceCount;
    private volatile string? _savedModelId; // A failed save clears it on another thread.
    private string? _replacedModelId; // The loaded model, when the user selected a model after it loaded.
    private readonly SynchronizationContext? _uiContext = SynchronizationContext.Current;

    public RuntimeViewModel(
        IRuntimePackageManager packageManager,
        IModelRuntimeManager runtimeManager,
        IDialogService dialogService,
        ISettingsStore settingsStore,
        SerialTaskQueue saveQueue,
        ILogger<RuntimeViewModel> logger)
    {
        _packageManager = packageManager;
        _runtimeManager = runtimeManager;
        _dialogService = dialogService;
        _settingsStore = settingsStore;
        _saveQueue = saveQueue;
        _logger = logger;
        Status = runtimeManager.Status;
        runtimeManager.StatusChanged += OnStatusChanged;
    }

    /// <summary>Raised on the UI thread.</summary>
    public event EventHandler? StatusUpdated;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(IsBusy), nameof(CanStop), nameof(IsModelLoaded))]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    public partial RuntimeStatus Status { get; private set; }

    /// <summary>
    /// The model that was ready or was selected in the settings last in this session. It is known before it is saved.
    /// </summary>
    public string? LastReadyModelId { get; private set; }

    public string StatusText => RuntimeMessages.GetStatus(Status);

    public bool IsBusy => Status.State is RuntimeState.Initializing or RuntimeState.LoadingModel or RuntimeState.Stopping;

    /// <summary>True while a model uses the engine files.</summary>
    public bool IsActive => Status.State is not (RuntimeState.NotInitialized or RuntimeState.Error);

    public bool CanStop => IsActive && Status.State != RuntimeState.Stopping;

    public bool IsModelLoaded => Status.State is RuntimeState.Ready or RuntimeState.Generating;

    [ObservableProperty]
    public partial IReadOnlyList<RuntimePackageItemViewModel> Packages { get; private set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    public partial string Prompt { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Answer { get; private set; } = string.Empty;

    /// <summary>Shows the packages that this hardware can use.</summary>
    public async Task LoadPackagesAsync(HardwareProfile profile)
    {
        if (Packages.Any(package => package.IsDownloading))
        {
            return;
        }

        var packages = await _packageManager.GetPackagesAsync();
        Packages = packages
            .Where(package => profile.AvailableBackends.Contains(package.Backends[0]))
            .Select(package => new RuntimePackageItemViewModel(package, _packageManager, _dialogService, _logger)
            {
                IsInUse = IsActive
            })
            .ToList();
    }

    /// <summary>
    /// Shows and saves the model that the user selected in the settings. On a failure it shows the last saved
    /// choice again, unless a newer choice exists, and throws. Call it on the UI thread.
    /// </summary>
    public async Task SelectModelAsync(string modelId)
    {
        var number = ++_choiceCount;
        // The loaded model must not replace this choice when it becomes ready after an answer.
        var choice = new ModelChoice(modelId, IsActive ? Status.ModelId : null);
        Apply(choice);
        try
        {
            // The queue gets the save before the first await, so the last choice is saved last.
            await SaveChoiceAsync(choice);
        }
        catch
        {
            if (number == _choiceCount)
            {
                Apply(_storedChoice);
            }

            throw;
        }
    }

    private void Apply(ModelChoice choice)
    {
        _replacedModelId = choice.ReplacedModelId;
        LastReadyModelId = choice.ModelId;
        _savedModelId = choice.ModelId;
        StatusUpdated?.Invoke(this, EventArgs.Empty);
    }

    // It does not need the UI thread, which is blocked while the window closes.
    private Task SaveChoiceAsync(ModelChoice choice) => _saveQueue.RunAsync(async () =>
    {
        await _settingsStore.UpdateUserSettingsAsync(
            settings => settings with { SelectedModelId = choice.ModelId }, CancellationToken.None)
            .ConfigureAwait(false);
        _storedChoice = choice;
    });

    [RelayCommand]
    private async Task StopAsync()
    {
        try
        {
            await _runtimeManager.StopAsync();
        }
        catch (Exception exception)
        {
            // The status already shows the error.
            _logger.LogError(exception, "The model could not stop");
        }
    }

    private bool CanSend() => Status.State == RuntimeState.Ready && !string.IsNullOrWhiteSpace(Prompt);

    [RelayCommand(CanExecute = nameof(CanSend), IncludeCancelCommand = true)]
    private async Task SendAsync(CancellationToken cancellationToken)
    {
        Answer = string.Empty;
        try
        {
            var request = new ModelRequest { Prompt = Prompt };
            await foreach (var text in _runtimeManager.GenerateStreamingAsync(request, cancellationToken))
            {
                Answer += text;
            }
        }
        catch (OperationCanceledException)
        {
            // The partial answer stays on the page.
        }
        catch (ModelRuntimeException exception)
        {
            _logger.LogError(exception, "The model could not answer");
            Answer = RuntimeMessages.GetError(exception.Error);
        }
    }

    private void OnStatusChanged(object? sender, RuntimeStatus status)
    {
        if (_uiContext is null)
        {
            ApplyStatus(status);
        }
        else
        {
            _uiContext.Post(_ => ApplyStatus(status), null);
        }
    }

    private void ApplyStatus(RuntimeStatus status)
    {
        Status = status;
        foreach (var package in Packages)
        {
            package.IsInUse = IsActive;
        }

        // A new load of a model is a new choice of the user.
        if (status.State is RuntimeState.NotInitialized or RuntimeState.Stopping or RuntimeState.Error
            || status.ModelId != _replacedModelId)
        {
            _replacedModelId = null;
        }

        var readyModelId = status.State == RuntimeState.Ready && status.ModelId != _replacedModelId
            ? status.ModelId
            : null;
        LastReadyModelId = readyModelId ?? LastReadyModelId;
        StatusUpdated?.Invoke(this, EventArgs.Empty);

        if (readyModelId is not null && readyModelId != _savedModelId)
        {
            _choiceCount++;
            _ = SaveSelectedModelAsync(readyModelId);
        }
    }

    /// <summary>
    /// Handles every error, because no caller waits for it. It does not continue on the UI thread, which is
    /// blocked while the window closes, so it must not change bound properties.
    /// </summary>
    private async Task SaveSelectedModelAsync(string modelId)
    {
        _savedModelId = modelId;
        try
        {
            await SaveChoiceAsync(new ModelChoice(modelId, null)).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // The next time the model is ready, the save runs again.
            _savedModelId = null;
            _logger.LogError(exception, "The selected model could not be saved");
        }
    }

    private sealed record ModelChoice(string? ModelId, string? ReplacedModelId);
}
