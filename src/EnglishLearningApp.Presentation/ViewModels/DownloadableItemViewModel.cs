using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>Shared download, progress and delete behavior for models and runtime packages.</summary>
public abstract partial class DownloadableItemViewModel(IDialogService dialogService, ILogger logger) : ObservableObject
{
    protected IDialogService DialogService { get; } = dialogService;

    public abstract string DisplayName { get; }

    public abstract Uri SourceUri { get; }

    protected abstract long DownloadSizeBytes { get; }

    protected abstract string License { get; }

    /// <summary>Extra text for the download confirmation.</summary>
    protected virtual string DownloadWarning => string.Empty;

    public string LicenseText => $"License: {License}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownload), nameof(CanDelete))]
    public partial bool IsInstalled { get; protected set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownload))]
    public partial bool IsDownloading { get; private set; }

    /// <summary>True while the runtime uses the files of this item.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDelete))]
    public partial bool IsInUse { get; set; }

    public bool CanDownload => !IsInstalled && !IsDownloading;

    public bool CanDelete => IsInstalled && !IsInUse;

    [ObservableProperty]
    public partial double ProgressValue { get; private set; }

    [ObservableProperty]
    public partial string ProgressText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; protected set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    protected virtual Task<bool> ConfirmDownloadAsync(string title, string message) =>
        DialogService.ConfirmAsync(title, message, "Download");

    protected abstract Task DownloadCoreAsync(IProgress<DownloadProgress> progress, CancellationToken cancellationToken);

    protected abstract Task DeleteCoreAsync();

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task DownloadAsync(CancellationToken cancellationToken)
    {
        var confirmed = await ConfirmDownloadAsync(
            $"Download {DisplayName}?",
            $"Size: {ByteSizeFormatter.Format(DownloadSizeBytes)}\nLicense: {License}\nSource: {SourceUri}{DownloadWarning}");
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
            await DownloadCoreAsync(new Progress<DownloadProgress>(ShowProgress), cancellationToken);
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
        var confirmed = await DialogService.ConfirmAsync(
            $"Delete {DisplayName}?",
            $"This removes the files from this computer. The download size is {ByteSizeFormatter.Format(DownloadSizeBytes)}.",
            "Delete");
        if (!confirmed)
        {
            return;
        }

        Message = string.Empty;
        try
        {
            await DeleteCoreAsync();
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
        logger.LogError(exception, "Operation failed for {DisplayName}", DisplayName);
        Message = (exception as ModelManagementException)?.Error switch
        {
            ModelManagementError.InsufficientDiskSpace => "There is not enough free disk space.",
            ModelManagementError.DownloadInterrupted =>
                "The download was interrupted. Check the connection, then select Download to continue.",
            ModelManagementError.InvalidModelFile => "The downloaded file is damaged and was deleted. Download it again.",
            ModelManagementError.UntrustedSource => "The download source is not trusted.",
            ModelManagementError.AlreadyDownloading => "Another download is running. Wait until it ends.",
            ModelManagementError.ModelNotFound => "The file was not found. Select Refresh.",
            ModelManagementError.FolderNotAccessible =>
                "The application cannot write to this folder. Select Download and choose another folder.",
            _ => "The operation failed. Try again."
        };
    }
}
