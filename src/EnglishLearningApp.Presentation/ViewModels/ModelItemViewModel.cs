using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>One catalog model with its compatibility and installation state.</summary>
public partial class ModelItemViewModel(
    ModelRecommendation recommendation,
    IModelManager modelManager,
    IModelRuntimeManager runtimeManager,
    IDialogService dialogService,
    ILogger logger) : DownloadableItemViewModel(dialogService, logger)
{
    private ModelRecommendation _recommendation = recommendation;
    private string _downloadFolder = string.Empty;

    public string ModelId => _recommendation.Model.ModelId;

    public override string DisplayName => _recommendation.Model.DisplayName;

    public override Uri SourceUri => new(_recommendation.Model.SourceUrl);

    protected override long DownloadSizeBytes => _recommendation.Model.DownloadSizeBytes;

    protected override string License => _recommendation.Model.License;

    protected override string DownloadWarning => _recommendation.IsCompatible
        ? string.Empty
        : "\n\nThis model does not fit in the free memory of this computer.";

    public string Details =>
        $"{_recommendation.Model.Quantization} · {ByteSizeFormatter.Format(DownloadSizeBytes)} download"
        + $" · about {ByteSizeFormatter.Format(_recommendation.EstimatedMemoryUsageBytes)} of memory";

    public string CompatibilityText => _recommendation.Compatibility switch
    {
        ModelCompatibility.Compatible => "Compatible",
        ModelCompatibility.Limited => "Slow on this computer",
        _ => "Not compatible"
    };

    public string Reason => _recommendation.Reason;

    [ObservableProperty]
    public partial bool IsRecommended { get; private set; }

    /// <summary>Folder of the installed model, or an empty string.</summary>
    [ObservableProperty]
    public partial string FolderText { get; private set; } = string.Empty;

    public void Update(ModelRecommendation recommendation, bool isRecommended, LocalModel? installedModel)
    {
        _recommendation = recommendation;
        IsRecommended = isRecommended;
        IsInstalled = installedModel is not null;
        FolderText = installedModel is null ? string.Empty : GetFolderText(Path.GetDirectoryName(installedModel.FilePath)!);

        // An empty name refreshes the properties that read the recommendation.
        OnPropertyChanged(string.Empty);
    }

    protected override async Task<bool> ConfirmDownloadAsync(string title, string message)
    {
        var suggestion = await modelManager.GetSuggestedFolderAsync(_recommendation.Model);
        var folder = await DialogService.ConfirmWithFolderAsync(title, message, suggestion, "Download");
        _downloadFolder = folder ?? string.Empty;
        return folder is not null;
    }

    protected override async Task DownloadCoreAsync(
        IProgress<DownloadProgress> progress, CancellationToken cancellationToken)
    {
        await modelManager.DownloadModelAsync(_recommendation.Model, _downloadFolder, progress, cancellationToken);
        FolderText = GetFolderText(_downloadFolder);
    }

    protected override async Task DeleteCoreAsync()
    {
        await modelManager.DeleteModelAsync(ModelId);
        FolderText = string.Empty;
    }

    private static string GetFolderText(string folder) => $"Folder: {folder}";

    [RelayCommand]
    private async Task RunAsync()
    {
        Message = string.Empty;
        try
        {
            await runtimeManager.StartAsync(ModelId);
        }
        catch (OperationCanceledException)
        {
            // The user stopped the model while it was loading.
        }
        catch (ModelRuntimeException exception)
        {
            Message = RuntimeMessages.GetError(exception.Error);
        }
        catch (Exception)
        {
            // The manager already wrote the details to the log.
            Message = RuntimeMessages.GetError(ModelRuntimeError.StartupFailed);
        }
    }
}
