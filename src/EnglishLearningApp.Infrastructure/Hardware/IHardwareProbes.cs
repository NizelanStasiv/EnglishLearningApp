using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Infrastructure.Hardware;

// Each probe reads one hardware component and throws when the component cannot be read.
// HardwareAnalyzer isolates the failures.

internal interface ICpuProbe
{
    CpuReading Read();
}

internal interface IMemoryProbe
{
    MemoryReading Read();
}

internal interface IGpuProbe
{
    IReadOnlyList<GpuInfo> Read();
}

internal interface IOperatingSystemProbe
{
    string Read();
}

internal interface IStorageProbe
{
    StorageReading Read();
}

internal interface IBackendProbe
{
    IReadOnlyList<string> Read(IReadOnlyList<GpuInfo> gpus);
}

internal sealed record CpuReading(string Name, int CoreCount, int LogicalProcessorCount);

internal sealed record MemoryReading(long TotalBytes, long AvailableBytes);

internal sealed record StorageReading(string Drive, long TotalBytes, long AvailableBytes);
