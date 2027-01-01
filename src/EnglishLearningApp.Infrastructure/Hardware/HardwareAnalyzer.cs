using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.Hardware;

/// <summary>
/// Builds a hardware profile from independent probes and caches it.
/// A failed probe marks its component as unavailable and does not stop the others.
/// </summary>
internal sealed class HardwareAnalyzer(
    ICpuProbe cpuProbe,
    IMemoryProbe memoryProbe,
    IGpuProbe gpuProbe,
    IOperatingSystemProbe operatingSystemProbe,
    IStorageProbe storageProbe,
    IBackendProbe backendProbe,
    ILogger<HardwareAnalyzer> logger) : IHardwareAnalyzer, IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private HardwareProfile? _cachedProfile;

    public Task<HardwareProfile> AnalyzeAsync(CancellationToken cancellationToken = default) =>
        GetProfileAsync(useCache: true, cancellationToken);

    public Task<HardwareProfile> RefreshAsync(CancellationToken cancellationToken = default) =>
        GetProfileAsync(useCache: false, cancellationToken);

    public void Dispose() => _gate.Dispose();

    private async Task<HardwareProfile> GetProfileAsync(bool useCache, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (useCache && _cachedProfile is not null)
            {
                return _cachedProfile;
            }

            // The probes call blocking native APIs, so they run off the caller's thread.
            _cachedProfile = await Task.Run(() => ReadProfile(cancellationToken), cancellationToken)
                .ConfigureAwait(false);
            return _cachedProfile;
        }
        finally
        {
            _gate.Release();
        }
    }

    private HardwareProfile ReadProfile(CancellationToken cancellationToken)
    {
        var unavailable = new List<HardwareComponent>();

        T ReadOrDefault<T>(HardwareComponent component, Func<T> read, T fallback)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return read();
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Hardware probe failed for {Component}", component);
                unavailable.Add(component);
                return fallback;
            }
        }

        var cpu = ReadOrDefault(HardwareComponent.Cpu, cpuProbe.Read, new CpuReading(string.Empty, 0, 0));
        var memory = ReadOrDefault(HardwareComponent.Memory, memoryProbe.Read, new MemoryReading(0, 0));
        var gpus = ReadOrDefault(HardwareComponent.Gpu, gpuProbe.Read, []);
        var operatingSystem = ReadOrDefault(HardwareComponent.OperatingSystem, operatingSystemProbe.Read, string.Empty);
        var storage = ReadOrDefault(HardwareComponent.Storage, storageProbe.Read, new StorageReading(string.Empty, 0, 0));
        var backends = ReadOrDefault<IReadOnlyList<string>>(
            HardwareComponent.Backends, () => backendProbe.Read(gpus), [InferenceBackends.Cpu]);
        cancellationToken.ThrowIfCancellationRequested();

        logger.LogInformation(
            "Hardware analyzed: {GpuCount} GPU(s), {BackendCount} backend(s), {UnavailableCount} unavailable component(s)",
            gpus.Count, backends.Count, unavailable.Count);

        return new HardwareProfile
        {
            CpuName = cpu.Name,
            CpuCoreCount = cpu.CoreCount,
            LogicalProcessorCount = cpu.LogicalProcessorCount,
            TotalRamBytes = memory.TotalBytes,
            AvailableRamBytes = memory.AvailableBytes,
            Gpus = gpus,
            OperatingSystem = operatingSystem,
            StorageDrive = storage.Drive,
            TotalDiskSpaceBytes = storage.TotalBytes,
            AvailableDiskSpaceBytes = storage.AvailableBytes,
            AvailableBackends = backends,
            UnavailableComponents = unavailable
        };
    }
}
