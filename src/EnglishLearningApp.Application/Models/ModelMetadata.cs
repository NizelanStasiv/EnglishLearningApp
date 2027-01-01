namespace EnglishLearningApp.Application.Models;

public sealed record ModelMetadata
{
    private const long ComputeBufferBytes = 512L * 1024 * 1024;
    private const double WeightOverhead = 0.05;

    public string ModelId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string ModelFamily { get; init; } = string.Empty;
    public long ParameterCount { get; init; }

    /// <summary>Parameters used for each token. Lower than <see cref="ParameterCount"/> for mixture-of-experts models.</summary>
    public long ActiveParameterCount { get; init; }

    /// <summary>Editorial order of expected answer quality. Higher is better. It is not a benchmark result.</summary>
    public int QualityRank { get; init; }

    public string GgufFileName { get; init; } = string.Empty;
    public string Quantization { get; init; } = string.Empty;
    public long DownloadSizeBytes { get; init; }
    public string Sha256 { get; init; } = string.Empty;
    public int RecommendedContextLength { get; init; }

    /// <summary>16-bit KV cache bytes for each context token, without sliding-window layers.</summary>
    public long KvCacheBytesPerToken { get; init; }

    /// <summary>KV cache of sliding-window layers for one sequence. It does not grow with the context.</summary>
    public long FixedKvCacheBytes { get; init; }

    public IReadOnlyList<string> SupportedBackends { get; init; } = [];
    public IReadOnlyList<string> Capabilities { get; init; } = [];
    public string DownloadUrl { get; init; } = string.Empty;
    public string SourceUrl { get; init; } = string.Empty;
    public string License { get; init; } = string.Empty;

    /// <summary>RAM for CPU-only inference at the recommended context length.</summary>
    public long EstimatedRamBytes => EstimateMemoryBytes(RecommendedContextLength);

    /// <summary>VRAM for full GPU offload at the recommended context length.</summary>
    public long EstimatedVramBytes => EstimateMemoryBytes(RecommendedContextLength);

    /// <summary>Conservative total: weights, KV cache and compute buffers.</summary>
    public long EstimateMemoryBytes(int contextLength) =>
        DownloadSizeBytes
        + (long)(DownloadSizeBytes * WeightOverhead)
        + (KvCacheBytesPerToken * contextLength)
        + FixedKvCacheBytes
        + ComputeBufferBytes;
}
