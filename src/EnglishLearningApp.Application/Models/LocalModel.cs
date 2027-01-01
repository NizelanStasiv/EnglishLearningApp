namespace EnglishLearningApp.Application.Models;

public sealed record LocalModel
{
    public string ModelId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string FilePath { get; init; } = string.Empty;
    public long FileSizeBytes { get; init; }
    public ModelMetadata? Metadata { get; init; }
}
