namespace EnglishLearningApp.Application.Models;

public sealed record ModelMetadata
{
    public string ModelId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string ModelFamily { get; init; } = string.Empty;
    public long ParameterCount { get; init; }
    public string GgufFileName { get; init; } = string.Empty;
    public string Quantization { get; init; } = string.Empty;
    public long DownloadSizeBytes { get; init; }
    public long EstimatedRamBytes { get; init; }
    public long EstimatedVramBytes { get; init; }
    public int RecommendedContextLength { get; init; }
    public IReadOnlyList<string> SupportedBackends { get; init; } = [];
    public IReadOnlyList<string> Capabilities { get; init; } = [];
    public string DownloadUrl { get; init; } = string.Empty;
    public string License { get; init; } = string.Empty;
}
