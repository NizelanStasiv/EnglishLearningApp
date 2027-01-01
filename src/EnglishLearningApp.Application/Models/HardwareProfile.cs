namespace EnglishLearningApp.Application.Models;

/// <summary>
/// Detected hardware. A component listed in <see cref="UnavailableComponents"/>
/// could not be read, and its properties hold default values.
/// </summary>
public sealed record HardwareProfile
{
    public string CpuName { get; init; } = string.Empty;
    public int CpuCoreCount { get; init; }
    public int LogicalProcessorCount { get; init; }
    public long TotalRamBytes { get; init; }
    public long AvailableRamBytes { get; init; }
    public IReadOnlyList<GpuInfo> Gpus { get; init; } = [];
    public string OperatingSystem { get; init; } = string.Empty;
    public string StorageDrive { get; init; } = string.Empty;
    public long TotalDiskSpaceBytes { get; init; }
    public long AvailableDiskSpaceBytes { get; init; }

    /// <summary>Values from <see cref="InferenceBackends"/>.</summary>
    public IReadOnlyList<string> AvailableBackends { get; init; } = [];

    public IReadOnlyList<HardwareComponent> UnavailableComponents { get; init; } = [];
}
