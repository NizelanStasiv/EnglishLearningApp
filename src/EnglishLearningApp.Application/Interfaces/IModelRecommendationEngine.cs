using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

public interface IModelRecommendationEngine
{
    Task<IReadOnlyList<ModelRecommendation>> GetRecommendationsAsync(
        HardwareProfile profile,
        CancellationToken cancellationToken = default);

    Task<ModelRecommendation> GetBestRecommendationAsync(
        HardwareProfile profile,
        CancellationToken cancellationToken = default);
}
