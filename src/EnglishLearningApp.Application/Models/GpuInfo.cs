namespace EnglishLearningApp.Application.Models;

public sealed record GpuInfo
{
    public string Manufacturer { get; init; } = string.Empty;
    public string Model { get; init; } = string.Empty;
    public long DedicatedMemoryBytes { get; init; }

    /// <summary>Free dedicated memory, or null when the vendor does not report it.</summary>
    public long? AvailableMemoryBytes { get; init; }
}
