namespace EnglishLearningApp.Application.Models;

public sealed record ModelRecommendation
{
    public ModelMetadata Model { get; init; } = null!;
    public bool IsCompatible { get; init; }
    public long EstimatedMemoryUsageBytes { get; init; }
    public string RecommendationReason { get; init; } = string.Empty;
    public string? IncompatibilityReason { get; init; }
}
