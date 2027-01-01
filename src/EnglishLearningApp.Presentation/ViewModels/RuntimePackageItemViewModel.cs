using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

public partial class RuntimePackageItemViewModel : DownloadableItemViewModel
{
    private readonly RuntimePackage _package;
    private readonly IRuntimePackageManager _packageManager;

    public RuntimePackageItemViewModel(
        RuntimePackage package, IRuntimePackageManager packageManager, IDialogService dialogService, ILogger logger)
        : base(dialogService, logger)
    {
        _package = package;
        _packageManager = packageManager;
        IsInstalled = package.IsInstalled;
    }

    public string PackageId => _package.PackageId;

    public override string DisplayName => _package.DisplayName;

    public override Uri SourceUri => new(_package.SourceUrl);

    protected override long DownloadSizeBytes => _package.DownloadSizeBytes;

    protected override string License => _package.License;

    public string Details =>
        $"{_package.Description} Version {_package.Version}, {ByteSizeFormatter.Format(DownloadSizeBytes)} download.";

    protected override Task DownloadCoreAsync(IProgress<DownloadProgress> progress, CancellationToken cancellationToken) =>
        _packageManager.InstallAsync(PackageId, progress, cancellationToken);

    protected override Task DeleteCoreAsync() => _packageManager.UninstallAsync(PackageId);
}
