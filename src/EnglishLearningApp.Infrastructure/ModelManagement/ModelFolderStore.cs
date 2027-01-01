using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.ModelManagement;

/// <summary>Remembers the folders that the user selected for models. The last used folder is first.</summary>
internal sealed class ModelFolderStore(ModelStorageOptions options, ILogger<ModelFolderStore> logger)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Returns every folder that can contain models, in order of preference.</summary>
    public async Task<IReadOnlyList<string>> GetFoldersAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await ReadAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RememberAsync(string folder, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var folders = await ReadAsync(cancellationToken).ConfigureAwait(false);
            if (IsSame(folders[0], folder))
            {
                return;
            }

            var updated = folders.Where(item => !IsSame(item, folder)).Prepend(folder).ToList();
            Directory.CreateDirectory(Path.GetDirectoryName(options.FolderListPath)!);
            var temporaryPath = options.FolderListPath + ".tmp";
            await File.WriteAllTextAsync(temporaryPath, JsonSerializer.Serialize(updated), cancellationToken)
                .ConfigureAwait(false);
            File.Move(temporaryPath, options.FolderListPath, overwrite: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<IReadOnlyList<string>> ReadAsync(CancellationToken cancellationToken)
    {
        List<string> saved = [];
        if (File.Exists(options.FolderListPath))
        {
            try
            {
                var json = await File.ReadAllTextAsync(options.FolderListPath, cancellationToken).ConfigureAwait(false);
                saved = JsonSerializer.Deserialize<List<string>>(json) ?? [];
            }
            catch (Exception exception) when (exception is JsonException or IOException)
            {
                logger.LogWarning(exception, "The model folder list is unreadable, default folders are used");
            }
        }

        return saved
            .Where(Path.IsPathFullyQualified)
            .Append(options.DefaultFolder)
            .Append(options.FallbackFolder)
            .Select(Normalize)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool IsSame(string first, string second) =>
        string.Equals(Normalize(first), Normalize(second), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
}
