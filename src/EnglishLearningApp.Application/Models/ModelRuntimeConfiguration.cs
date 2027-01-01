namespace EnglishLearningApp.Application.Models;

public sealed record ModelRuntimeConfiguration
{
    /// <summary>The runtime selects the number of GPU layers from the free GPU memory.</summary>
    public const int AutomaticGpuLayers = -1;

    public string ModelPath { get; init; } = string.Empty;
    public int ContextLength { get; init; } = 2048;
    public int GpuLayers { get; init; }
    public int ThreadCount { get; init; }
    public string Backend { get; init; } = InferenceBackends.Cpu;
}
