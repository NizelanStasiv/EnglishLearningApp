using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>One catalog model with its compatibility, installation state and download progress.</summary>
public partial class ModelItemViewModel : ObservableObject
{
    private readonly IModelManager _modelManager;
    private readonly IDialogService _dialogService;
    private readonly ILogger _logger;
    private ModelRecommendation _recommendation;

    public ModelItemViewModel(
        ModelRecommendation recommendation, IModelManager modelManager, IDialogService dialogService, ILogger logger)
    {
        _recommendation = recommendation;
        _modelManager = modelManager;
        _dialogService = dialogService;
        _logger = logger;
    }

    public string ModelId => _recommendation.Model.ModelId;

    public string DisplayName => _recommendation.Model.DisplayName;

    public string Details =>
        $"{_recommendation.Model.Quantization} · {ByteSizeFormatter.Format(_recommendation.Model.DownloadSizeBytes)} download"
        + $" · about {ByteSizeFormatter.Format(_recommendation.EstimatedMemoryUsageBytes)} of memory";

    public string LicenseText => $"License: {_recommendation.Model.License}";

    public Uri SourceUri => new(_recommendation.Model.SourceUrl);

    public string CompatibilityText => _recommendation.Compatibility switch
    {
        ModelCompatibility.Compatible => "Compatible",
        ModelCompatibility.Limited => "Slow on this computer",
        _ => "Not compatible"
    };

    public string Reason => _recommendation.Reason;

    [ObservableProperty]
    public partial bool IsRecommended { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownload))]
    public partial bool IsInstalled { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownload))]
    public partial bool IsDownloading { get; private set; }

    public bool CanDownload => !IsInstalled && !IsDownloading;

    [ObservableProperty]
    public partial double ProgressValue { get; private set; }

    [ObservableProperty]
    public partial string ProgressText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    public void Update(ModelRecommendation recommendation, bool isRecommended, bool isInstalled)
    {
        _recommendation = recommendation;
        IsRecommended = isRecommended;
        IsInstalled = isInstalled;

        // An empty name refreshes the properties that read the recommendation.
        OnPropertyChanged(string.Empty);
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task DownloadAsync(CancellationToken cancellationToken)
    {
        var model = _recommendation.Model;
        var warning = _recommendation.IsCompatible
            ? string.Empty
            : "\n\nThis model does not fit in the free memory of this computer.";
        var confirmed = await _dialogService.ConfirmAsync(
            $"Download {model.DisplayName}?",
            $"Size: {ByteSizeFormatter.Format(model.DownloadSizeBytes)}\nLicense: {model.License}\nSource: {model.SourceUrl}{warning}",
            "Download");
        if (!confirmed || cancellationToken.IsCancellationRequested)
        {
            return;
        }

        Message = string.Empty;
        ProgressValue = 0;
        ProgressText = "Starting…";
        IsDownloading = true;
        try
        {
            await _modelManager.DownloadModelAsync(
                model, new Progress<DownloadProgress>(ShowProgress), cancellationToken);
            IsInstalled = true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Message = "Download stopped. Select Download to continue from the same point.";
        }
        catch (Exception exception)
        {
            ShowError(exception);
        }
        finally
        {
            IsDownloading = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        var confirmed = await _dialogService.ConfirmAsync(
            $"Delete {DisplayName}?",
            $"This frees {ByteSizeFormatter.Format(_recommendation.Model.DownloadSizeBytes)}. You can download the model again.",
            "Delete");
        if (!confirmed)
        {
            return;
        }

        Message = string.Empty;
        try
        {
            await _modelManager.DeleteModelAsync(ModelId);
            IsInstalled = false;
        }
        catch (Exception exception)
        {
            ShowError(exception);
        }
    }

    private void ShowProgress(DownloadProgress progress)
    {
        ProgressValue = progress.ProgressPercentage;
        ProgressText = progress.IsVerifying
            ? "Checking the file…"
            : $"{ByteSizeFormatter.Format(progress.DownloadedBytes)} of {ByteSizeFormatter.Format(progress.TotalBytes)}";
    }

    private void ShowError(Exception exception)
    {
        _logger.LogError(exception, "Model operation failed for {ModelId}", ModelId);
        Message = (exception as ModelManagementException)?.Error switch
        {
            ModelManagementError.InsufficientDiskSpace => "There is not enough free disk space.",
            ModelManagementError.DownloadInterrupted =>
                "The download was interrupted. Check the connection, then select Download to continue.",
            ModelManagementError.InvalidModelFile => "The downloaded file is damaged and was deleted. Download it again.",
            ModelManagementError.UntrustedSource => "The model source is not trusted.",
            ModelManagementError.AlreadyDownloading => "This model is already downloading.",
            ModelManagementError.ModelNotFound => "The model file was not found. Select Refresh.",
            _ => "The operation failed. Try again."
        };
    }
}
