using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Infrastructure.Downloads;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.LlamaCpp;

/// <summary>
/// Installs llama.cpp builds. The package directory gets its final name after every archive is verified
/// and extracted, so a directory with the final name is always complete.
/// </summary>
internal sealed class LlamaCppPackageManager(
    FileDownloader downloader,
    LlamaCppOptions options,
    ILogger<LlamaCppPackageManager> logger,
    IReadOnlyList<LlamaCppPackage>? packages = null) : IRuntimePackageManager
{
    private const string ServerFileName = "llama-server.exe";

    private readonly IReadOnlyList<LlamaCppPackage> _packages = (packages ?? LlamaCppPackages.All)
        .Where(package => package.Architecture == RuntimeInformation.ProcessArchitecture)
        .ToList();
    private readonly SemaphoreSlim _gate = new(1, 1);

    public Task<IReadOnlyList<RuntimePackage>> GetPackagesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<RuntimePackage>>(_packages
            .Select(package => new RuntimePackage
            {
                PackageId = package.Id,
                DisplayName = package.DisplayName,
                Version = LlamaCppPackages.Version,
                Description = package.Description,
                DownloadSizeBytes = package.Archives.Sum(archive => archive.SizeBytes),
                License = package.License,
                SourceUrl = LlamaCppPackages.SourceUrl,
                Backends = package.Backends,
                IsInstalled = File.Exists(GetServerPath(package))
            })
            .ToList());
    }

    /// <summary>Returns the server of an installed package for the backend, or null.</summary>
    public string? FindServer(string backend) => _packages
        .Where(package => package.Backends.Contains(backend))
        .Select(GetServerPath)
        .FirstOrDefault(File.Exists);

    public async Task InstallAsync(
        string packageId, IProgress<DownloadProgress> progress, CancellationToken cancellationToken = default)
    {
        var package = FindPackage(packageId);
        if (!await _gate.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            throw new ModelManagementException(
                ModelManagementError.AlreadyDownloading, "Another runtime package is being installed.");
        }

        try
        {
            if (File.Exists(GetServerPath(package)))
            {
                return;
            }

            await InstallCoreAsync(package, progress, cancellationToken).ConfigureAwait(false);
            logger.LogInformation("Runtime package {PackageId} installed", packageId);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UninstallAsync(string packageId, CancellationToken cancellationToken = default)
    {
        var directory = GetPackageDirectory(FindPackage(packageId));
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (Directory.Exists(directory))
            {
                // The move fails as a whole while the server runs, so the package stays complete.
                var removed = directory + ".deleted";
                DeleteDirectory(removed);
                Directory.Move(directory, removed);
                Directory.Delete(removed, recursive: true);
                logger.LogInformation("Runtime package {PackageId} deleted", packageId);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task InstallCoreAsync(
        LlamaCppPackage package, IProgress<DownloadProgress> progress, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(options.Directory);
        var totalBytes = package.Archives.Sum(archive => archive.SizeBytes);
        var completedBytes = 0L;
        var archivePaths = new List<string>();

        foreach (var archive in package.Archives)
        {
            var path = Path.Combine(options.Directory, archive.FileName + ".partial");
            var offset = completedBytes;
            var archiveProgress = new RelayProgress(value => progress.Report(new DownloadProgress
            {
                TotalBytes = totalBytes,
                DownloadedBytes = offset + value.DownloadedBytes
            }));
            await downloader.DownloadAsync(
                new RemoteFile(LlamaCppPackages.GetUrl(archive), archive.SizeBytes), path, archiveProgress, cancellationToken)
                .ConfigureAwait(false);
            await VerifyAsync(path, archive, cancellationToken).ConfigureAwait(false);
            completedBytes += archive.SizeBytes;
            archivePaths.Add(path);
        }

        progress.Report(new DownloadProgress { TotalBytes = totalBytes, DownloadedBytes = totalBytes, IsVerifying = true });

        var finalDirectory = GetPackageDirectory(package);
        var stagingDirectory = finalDirectory + ".staging";
        DeleteDirectory(stagingDirectory);
        try
        {
            foreach (var path in archivePaths)
            {
                // Extraction rejects entries that point outside the target directory.
                await ZipFile.ExtractToDirectoryAsync(path, stagingDirectory, overwriteFiles: true, cancellationToken)
                    .ConfigureAwait(false);
            }

            if (!File.Exists(Path.Combine(stagingDirectory, ServerFileName)))
            {
                throw new ModelManagementException(
                    ModelManagementError.InvalidModelFile, $"The package does not contain {ServerFileName}.");
            }

            DeleteDirectory(finalDirectory);
            Directory.Move(stagingDirectory, finalDirectory);
        }
        finally
        {
            DeleteDirectory(stagingDirectory);
        }

        archivePaths.ForEach(File.Delete);
    }

    private static async Task VerifyAsync(string path, LlamaCppArchive archive, CancellationToken cancellationToken)
    {
        string hash;
        await using (var stream = File.OpenRead(path))
        {
            hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        }

        if (!string.Equals(hash, archive.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(path);
            throw new ModelManagementException(
                ModelManagementError.InvalidModelFile, $"The checksum of {archive.FileName} does not match.");
        }
    }

    private LlamaCppPackage FindPackage(string packageId) =>
        _packages.FirstOrDefault(package => package.Id == packageId)
        ?? throw new ModelManagementException(ModelManagementError.ModelNotFound, $"Unknown runtime package {packageId}.");

    private string GetPackageDirectory(LlamaCppPackage package) =>
        Path.Combine(options.Directory, $"{package.Id}-{LlamaCppPackages.Version}");

    private string GetServerPath(LlamaCppPackage package) =>
        Path.Combine(GetPackageDirectory(package), ServerFileName);

    private static void DeleteDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    // Progress<T> would post each report to another thread and could change the order.
    private sealed class RelayProgress(Action<DownloadProgress> report) : IProgress<DownloadProgress>
    {
        public void Report(DownloadProgress value) => report(value);
    }
}
