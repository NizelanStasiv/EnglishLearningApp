using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

public interface IRuntimePackageManager
{
    /// <summary>Returns the packages for this processor architecture.</summary>
    Task<IReadOnlyList<RuntimePackage>> GetPackagesAsync(CancellationToken cancellationToken = default);

    Task InstallAsync(string packageId, IProgress<DownloadProgress> progress, CancellationToken cancellationToken = default);
    Task UninstallAsync(string packageId, CancellationToken cancellationToken = default);
}
