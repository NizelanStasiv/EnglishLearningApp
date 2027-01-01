using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>Registered as a singleton so that downloads continue while the user opens other pages.</summary>
public partial class AIModelsViewModel : ObservableObject
{
    private readonly IHardwareAnalyzer _hardwareAnalyzer;
    private readonly IModelRecommendationEngine _recommendationEngine;
    private readonly IModelManager _modelManager;
    private readonly IModelRuntimeManager _runtimeManager;
    private readonly IDialogService _dialogService;
    private readonly ISettingsStore _settingsStore;
    private readonly ILogger<AIModelsViewModel> _logger;

    public AIModelsViewModel(
        IHardwareAnalyzer hardwareAnalyzer,
        IModelRecommendationEngine recommendationEngine,
        IModelManager modelManager,
        IModelRuntimeManager runtimeManager,
        RuntimeViewModel runtime,
        IDialogService dialogService,
        ISettingsStore settingsStore,
        ILogger<AIModelsViewModel> logger)
    {
        _hardwareAnalyzer = hardwareAnalyzer;
        _recommendationEngine = recommendationEngine;
        _modelManager = modelManager;
        _runtimeManager = runtimeManager;
        _dialogService = dialogService;
        _settingsStore = settingsStore;
        _logger = logger;
        Runtime = runtime;
        Runtime.StatusUpdated += (_, _) => MarkModelInUse();
    }

    public RuntimeViewModel Runtime { get; }

    [ObservableProperty]
    public partial string Title { get; set; } = "AI Models";

    [ObservableProperty]
    public partial IReadOnlyList<ModelItemViewModel> Models { get; private set; } = [];

    [ObservableProperty]
    public partial string HardwareSummary { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string RecommendationSummary { get; private set; } = string.Empty;

    /// <summary>True when the compatibility is shown for the processor only.</summary>
    [ObservableProperty]
    public partial bool IsCpuOnly { get; private set; }

    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    /// <summary>Reads free memory again, because it changes when other applications start or stop.</summary>
    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsLoading = true;
        Message = string.Empty;
        try
        {
            var profile = await _hardwareAnalyzer.RefreshAsync();
            var useCpuOnly = await _settingsStore.ReadUseCpuOnlyAsync(_logger);
            var allowed = BackendRule.Apply(profile, useCpuOnly);
            var recommendations = await _recommendationEngine.GetRecommendationsAsync(allowed);
            var best = await _recommendationEngine.GetBestRecommendationAsync(allowed);
            var installed = await _modelManager.GetInstalledModelsAsync();
            await Runtime.LoadPackagesAsync(profile);
            IsCpuOnly = useCpuOnly;
            Show(profile, recommendations, best, installed.ToDictionary(model => model.ModelId));
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Model list could not be loaded");
            Message = "The model list could not be loaded. Select Refresh to try again.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void Show(
        HardwareProfile profile, IReadOnlyList<ModelRecommendation> recommendations,
        ModelRecommendation? best, Dictionary<string, LocalModel> installedModels)
    {
        var gpus = profile.Gpus.Count == 0 ? "no GPU" : string.Join(", ", profile.Gpus.Select(gpu => gpu.Model));
        HardwareSummary = $"{ByteSizeFormatter.Format(profile.AvailableRamBytes)} of RAM available · {gpus}";
        RecommendationSummary = best is null
            ? "No model in the catalog fits in the free memory. Close other applications, then select Refresh."
            : $"Recommended for this computer: {best.Model.DisplayName}";

        // Existing items stay, because they can hold a running download.
        var existing = Models.ToDictionary(item => item.ModelId);
        Models = recommendations
            .Select(recommendation =>
            {
                var id = recommendation.Model.ModelId;
                var item = existing.GetValueOrDefault(id)
                    ?? new ModelItemViewModel(
                        recommendation, _modelManager, _runtimeManager, _dialogService, _logger);
                item.Update(recommendation, id == best?.Model.ModelId, installedModels.GetValueOrDefault(id));
                return item;
            })
            .ToList();
        MarkModelInUse();
    }

    private void MarkModelInUse()
    {
        foreach (var model in Models)
        {
            model.IsInUse = Runtime.IsActive && model.ModelId == Runtime.Status.ModelId;
        }
    }
}
