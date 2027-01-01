using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

public interface IModelCatalog
{
    Task<IReadOnlyList<ModelMetadata>> GetModelsAsync(CancellationToken cancellationToken = default);
}
