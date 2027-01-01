using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

public interface IModelManager
{
    Task<IReadOnlyList<LocalModel>> GetInstalledModelsAsync(CancellationToken cancellationToken = default);
    Task DownloadModelAsync(ModelMetadata model, IProgress<DownloadProgress> progress, CancellationToken cancellationToken = default);
    Task DeleteModelAsync(string modelId, CancellationToken cancellationToken = default);
    Task<bool> IsModelInstalledAsync(string modelId, CancellationToken cancellationToken = default);
    Task ValidateModelAsync(string modelPath, CancellationToken cancellationToken = default);
}
