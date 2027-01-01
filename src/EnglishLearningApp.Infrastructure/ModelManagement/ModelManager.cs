using System.Collections.Concurrent;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Infrastructure.Downloads;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.ModelManagement;

/// <summary>
/// Stores GGUF files in the folders that the user selects. A download goes to a ".partial" file and gets its final name
/// only after the checksum matches, so a file with the final name is always complete.
/// </summary>
internal sealed class ModelManager(
    IModelCatalog catalog,
    FileDownloader downloader,
    ModelFolderStore folderStore,
    ILogger<ModelManager> logger) : IModelManager
{
    private const string ModelExtension = ".gguf";
    private const string PartialExtension = ".partial";

    private readonly ConcurrentDictionary<string, byte> _activeDownloads = new(StringComparer.OrdinalIgnoreCase);

    public async Task<IReadOnlyList<LocalModel>> GetInstalledModelsAsync(CancellationToken cancellationToken = default)
    {
        var models = await catalog.GetModelsAsync(cancellationToken).ConfigureAwait(false);
        var catalogByFile = models.ToDictionary(model => model.GgufFileName, StringComparer.OrdinalIgnoreCase);
        var folders = await folderStore.GetFoldersAsync(cancellationToken).ConfigureAwait(false);
        var installed = new List<LocalModel>();

        foreach (var folder in folders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                installed.AddRange(ReadFolder(folder, catalogByFile));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // For example, a removable drive is not connected.
                logger.LogWarning(exception, "Model folder {Folder} is not accessible", folder);
            }
        }

        return installed.DistinctBy(model => model.ModelId).ToList();
    }

    public async Task<string> GetSuggestedFolderAsync(ModelMetadata model, CancellationToken cancellationToken = default)
    {
        var folders = await folderStore.GetFoldersAsync(cancellationToken).ConfigureAwait(false);
        return folders.FirstOrDefault(folder => File.Exists(GetModelPath(folder, model) + PartialExtension))
            ?? folders[0];
    }

    public async Task<bool> IsModelInstalledAsync(string modelId, CancellationToken cancellationToken = default) =>
        await FindInstalledAsync(modelId, cancellationToken).ConfigureAwait(false) is not null;

    public async Task DownloadModelAsync(
        ModelMetadata model, string folder, IProgress<DownloadProgress> progress,
        CancellationToken cancellationToken = default)
    {
        var finalPath = GetModelPath(folder, model);
        if (!_activeDownloads.TryAdd(model.GgufFileName, 0))
        {
            throw new ModelManagementException(
                ModelManagementError.AlreadyDownloading, $"{model.ModelId} is already downloading.");
        }

        try
        {
            if (await IsModelInstalledAsync(model.ModelId, cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            await PrepareFolderAsync(folder, cancellationToken).ConfigureAwait(false);
            var partialPath = finalPath + PartialExtension;
            await downloader.DownloadAsync(
                new RemoteFile(model.DownloadUrl, model.DownloadSizeBytes), partialPath, progress, cancellationToken)
                .ConfigureAwait(false);

            progress.Report(new DownloadProgress
            {
                TotalBytes = model.DownloadSizeBytes,
                DownloadedBytes = model.DownloadSizeBytes,
                IsVerifying = true
            });
            try
            {
                await GgufFileValidator.ValidateAsync(partialPath, model, cancellationToken).ConfigureAwait(false);
            }
            catch (ModelManagementException)
            {
                // A damaged file cannot be resumed.
                File.Delete(partialPath);
                throw;
            }

            File.Move(partialPath, finalPath, overwrite: true);
            logger.LogInformation("Model {ModelId} installed", model.ModelId);
        }
        finally
        {
            _activeDownloads.TryRemove(model.GgufFileName, out _);
        }
    }

    public async Task DeleteModelAsync(string modelId, CancellationToken cancellationToken = default)
    {
        // The path comes from the directory listing, never from the caller's ID.
        var model = await FindInstalledAsync(modelId, cancellationToken).ConfigureAwait(false)
            ?? throw new ModelManagementException(
                ModelManagementError.ModelNotFound, $"{modelId} is not installed.");

        File.Delete(model.FilePath);
        logger.LogInformation("Model {ModelId} deleted", modelId);
    }

    public async Task ValidateModelAsync(string modelPath, CancellationToken cancellationToken = default)
    {
        var models = await catalog.GetModelsAsync(cancellationToken).ConfigureAwait(false);
        var metadata = models.FirstOrDefault(model =>
            string.Equals(model.GgufFileName, Path.GetFileName(modelPath), StringComparison.OrdinalIgnoreCase));
        await GgufFileValidator.ValidateAsync(modelPath, metadata, cancellationToken).ConfigureAwait(false);
    }

    private async Task<LocalModel?> FindInstalledAsync(string modelId, CancellationToken cancellationToken)
    {
        var installed = await GetInstalledModelsAsync(cancellationToken).ConfigureAwait(false);
        return installed.FirstOrDefault(model => model.ModelId == modelId);
    }

    private IEnumerable<LocalModel> ReadFolder(string folder, Dictionary<string, ModelMetadata> catalogByFile)
    {
        var directory = new DirectoryInfo(folder);
        if (!directory.Exists)
        {
            yield break;
        }

        foreach (var file in directory.EnumerateFiles("*" + ModelExtension))
        {
            var metadata = catalogByFile.GetValueOrDefault(file.Name);
            if (metadata is not null && metadata.DownloadSizeBytes != file.Length)
            {
                logger.LogWarning("Model file {FileName} has an unexpected size and is ignored", file.Name);
                continue;
            }

            var name = Path.GetFileNameWithoutExtension(file.Name);
            yield return new LocalModel
            {
                ModelId = metadata?.ModelId ?? name,
                DisplayName = metadata?.DisplayName ?? name,
                FilePath = file.FullName,
                FileSizeBytes = file.Length,
                Metadata = metadata
            };
        }
    }

    /// <summary>Checks that the application can write to the folder before the download starts.</summary>
    private async Task PrepareFolderAsync(string folder, CancellationToken cancellationToken)
    {
        try
        {
            Directory.CreateDirectory(folder);
            await using (File.Create(
                Path.Combine(folder, Path.GetRandomFileName()), bufferSize: 1, FileOptions.DeleteOnClose))
            {
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ModelManagementException(
                ModelManagementError.FolderNotAccessible, "The application cannot write to the folder.", exception);
        }

        // Remember it now, so an unfinished download is found later.
        await folderStore.RememberAsync(folder, cancellationToken).ConfigureAwait(false);
    }

    private static string GetModelPath(string folder, ModelMetadata model)
    {
        var name = model.GgufFileName;
        if (name != Path.GetFileName(name) || !name.EndsWith(ModelExtension, StringComparison.OrdinalIgnoreCase))
        {
            throw new ModelManagementException(
                ModelManagementError.UntrustedSource, "The model file name is not a plain GGUF file name.");
        }

        return Path.Combine(folder, name);
    }
}
