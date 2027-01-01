using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

public interface IModelManager
{
    Task<IReadOnlyList<LocalModel>> GetInstalledModelsAsync(CancellationToken cancellationToken = default);
    /// <summary>Returns the folder to suggest: one with an unfinished download, the last used one, or the default.</summary>
    Task<string> GetSuggestedFolderAsync(ModelMetadata model, CancellationToken cancellationToken = default);

    /// <summary>Downloads to the folder and remembers it, so the model is found after a restart.</summary>
    Task DownloadModelAsync(ModelMetadata model, string folder, IProgress<DownloadProgress> progress, CancellationToken cancellationToken = default);
    Task DeleteModelAsync(string modelId, CancellationToken cancellationToken = default);
    Task<bool> IsModelInstalledAsync(string modelId, CancellationToken cancellationToken = default);
    Task ValidateModelAsync(string modelPath, CancellationToken cancellationToken = default);
}
