using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>Registered as a singleton so that downloads continue while the user opens other pages.</summary>
public partial class AIModelsViewModel(
    IHardwareAnalyzer hardwareAnalyzer,
    IModelRecommendationEngine recommendationEngine,
    IModelManager modelManager,
    IDialogService dialogService,
    ILogger<AIModelsViewModel> logger) : ObservableObject
{
    [ObservableProperty]
    public partial string Title { get; set; } = "AI Models";

    [ObservableProperty]
    public partial IReadOnlyList<ModelItemViewModel> Models { get; private set; } = [];

    [ObservableProperty]
    public partial string HardwareSummary { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string RecommendationSummary { get; private set; } = string.Empty;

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
            var profile = await hardwareAnalyzer.RefreshAsync();
            var recommendations = await recommendationEngine.GetRecommendationsAsync(profile);
            var best = await recommendationEngine.GetBestRecommendationAsync(profile);
            var installed = await modelManager.GetInstalledModelsAsync();
            Show(profile, recommendations, best, installed.Select(model => model.ModelId).ToHashSet());
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Model list could not be loaded");
            Message = "The model list could not be loaded. Select Refresh to try again.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void Show(
        HardwareProfile profile, IReadOnlyList<ModelRecommendation> recommendations,
        ModelRecommendation? best, HashSet<string> installedIds)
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
                    ?? new ModelItemViewModel(recommendation, modelManager, dialogService, logger);
                item.Update(recommendation, id == best?.Model.ModelId, installedIds.Contains(id));
                return item;
            })
            .ToList();
    }
}
