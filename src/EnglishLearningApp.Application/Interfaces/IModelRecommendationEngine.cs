using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

public interface IModelRecommendationEngine
{
    Task<IReadOnlyList<ModelRecommendation>> GetRecommendationsAsync(
        HardwareProfile profile,
        CancellationToken cancellationToken = default);

    /// <summary>Returns null when no catalog model can run on this hardware.</summary>
    Task<ModelRecommendation?> GetBestRecommendationAsync(
        HardwareProfile profile,
        CancellationToken cancellationToken = default);
}
