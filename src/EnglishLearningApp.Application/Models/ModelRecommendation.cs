namespace EnglishLearningApp.Application.Models;

public sealed record ModelRecommendation
{
    public required ModelMetadata Model { get; init; }
    public ModelCompatibility Compatibility { get; init; }
    public ModelPlacement Placement { get; init; }

    /// <summary>Value from <see cref="InferenceBackends"/>.</summary>
    public string Backend { get; init; } = InferenceBackends.Cpu;

    public long EstimatedMemoryUsageBytes { get; init; }

    /// <summary>Explains the compatibility result, including why a model cannot run.</summary>
    public string Reason { get; init; } = string.Empty;

    public bool IsCompatible => Compatibility != ModelCompatibility.Incompatible;
}

public enum ModelCompatibility
{
    Incompatible,

    /// <summary>The model fits in memory but is expected to be slow.</summary>
    Limited,
    Compatible
}

public enum ModelPlacement
{
    None,
    Cpu,
    GpuAndCpu,
    Gpu
}
