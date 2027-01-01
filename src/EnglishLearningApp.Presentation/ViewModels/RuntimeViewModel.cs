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
    private readonly ILogger<RuntimeViewModel> _logger;
    private volatile string? _savedModelId; // A failed save clears it on another thread.
    private readonly SynchronizationContext? _uiContext = SynchronizationContext.Current;

    public RuntimeViewModel(
        IRuntimePackageManager packageManager,
        IModelRuntimeManager runtimeManager,
        IDialogService dialogService,
        ISettingsStore settingsStore,
        ILogger<RuntimeViewModel> logger)
    {
        _packageManager = packageManager;
        _runtimeManager = runtimeManager;
        _dialogService = dialogService;
        _settingsStore = settingsStore;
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

    /// <summary>The model that was ready last in this session. It is known before it is saved.</summary>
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

        var readyModelId = status.State == RuntimeState.Ready ? status.ModelId : null;
        LastReadyModelId = readyModelId ?? LastReadyModelId;
        StatusUpdated?.Invoke(this, EventArgs.Empty);

        if (readyModelId is not null && readyModelId != _savedModelId)
        {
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
            var settings = await _settingsStore.GetUserSettingsAsync(CancellationToken.None).ConfigureAwait(false);
            if (settings.SelectedModelId != modelId)
            {
                await _settingsStore.SaveUserSettingsAsync(
                    settings with { SelectedModelId = modelId }, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            // The next time the model is ready, the save runs again.
            _savedModelId = null;
            _logger.LogError(exception, "The selected model could not be saved");
        }
    }
}
