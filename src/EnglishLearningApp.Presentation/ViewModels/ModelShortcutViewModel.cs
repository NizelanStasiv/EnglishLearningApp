using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>Tells that an operation needs a model, and offers to run the selected one.</summary>
public partial class ModelShortcutViewModel : ObservableObject
{
    private readonly ISettingsStore _settingsStore;
    private readonly IModelManager _modelManager;
    private readonly IModelCatalog _modelCatalog;
    private readonly IModelRuntimeManager _runtimeManager;
    private readonly ILogger<ModelShortcutViewModel> _logger;
    private string? _selectedModelId;
    private string? _seenModelId;

    public ModelShortcutViewModel(
        ISettingsStore settingsStore,
        IModelManager modelManager,
        IModelCatalog modelCatalog,
        IModelRuntimeManager runtimeManager,
        RuntimeViewModel runtime,
        ILogger<ModelShortcutViewModel> logger)
    {
        _settingsStore = settingsStore;
        _modelManager = modelManager;
        _modelCatalog = modelCatalog;
        _runtimeManager = runtimeManager;
        _logger = logger;
        Runtime = runtime;
        runtime.StatusUpdated += (_, _) =>
        {
            OnPropertyChanged(nameof(NeedsModel));
            OnPropertyChanged(nameof(CanRunSelectedModel));
            // The warning of a failed start is old when a model runs.
            if (runtime.IsModelLoaded)
            {
                Message = string.Empty;
            }

            if (runtime.LastReadyModelId != _seenModelId)
            {
                _seenModelId = runtime.LastReadyModelId;
                // It handles every error.
                _ = LoadAsync();
            }
        };
    }

    public RuntimeViewModel Runtime { get; }

    public bool NeedsModel => !Runtime.IsModelLoaded;

    /// <summary>Button text for the selected model, or an empty string if that model is not installed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRunSelectedModel))]
    public partial string RunModelText { get; private set; } = string.Empty;

    public bool CanRunSelectedModel => NeedsModel && !Runtime.IsBusy && RunModelText.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    /// <summary>Reads the selected model. It handles every error.</summary>
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task LoadAsync()
    {
        try
        {
            // The model that was ready last is newer than the stored one, which can still be saving.
            var chosenId = Runtime.LastReadyModelId;
            var id = chosenId
                ?? (await _settingsStore.GetUserSettingsAsync(CancellationToken.None)).SelectedModelId;
            var text = string.Empty;
            if (id is not null && await _modelManager.IsModelInstalledAsync(id))
            {
                var models = await _modelCatalog.GetModelsAsync();
                if (models.FirstOrDefault(model => model.ModelId == id) is { } model)
                {
                    text = $"Run {model.DisplayName}";
                }
            }

            // A choice that changed during this load has its own load.
            if (chosenId != Runtime.LastReadyModelId)
            {
                return;
            }

            _selectedModelId = id;
            RunModelText = text;
        }
        catch (Exception exception)
        {
            // Only the shortcut is missing. The user can still run a model on the AI Models page.
            _logger.LogError(exception, "The selected model could not be read");
            RunModelText = string.Empty;
        }
    }

    [RelayCommand]
    private async Task RunSelectedModelAsync()
    {
        if (_selectedModelId is not { } modelId)
        {
            return;
        }

        Message = string.Empty;
        Message = await _runtimeManager.TryStartAsync(modelId);
    }
}
