using EnglishLearningApp.Application.Models;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.Hardware;

internal interface IGraphicsAdapterSource
{
    IReadOnlyList<GraphicsAdapter> GetAdapters();
}

internal interface INvidiaMemorySource
{
    IReadOnlyList<NvidiaMemory> GetMemory();
}

internal sealed record GraphicsAdapter(
    string Name, uint VendorId, uint DeviceId, long DedicatedMemoryBytes, bool IsVirtual);

internal sealed record NvidiaMemory(uint DeviceId, long FreeBytes);

/// <summary>Combines adapters of every vendor with free-memory data for NVIDIA adapters.</summary>
internal sealed class GpuProbe(
    IGraphicsAdapterSource adapterSource,
    INvidiaMemorySource nvidiaMemorySource,
    ILogger<GpuProbe> logger) : IGpuProbe
{
    public IReadOnlyList<GpuInfo> Read()
    {
        var adapters = adapterSource.GetAdapters().Where(adapter => !adapter.IsVirtual).ToList();
        var nvidiaMemory = adapters.Any(adapter => adapter.VendorId == GpuVendors.NvidiaId)
            ? ReadNvidiaMemory()
            : [];

        return adapters
            .OrderByDescending(adapter => adapter.DedicatedMemoryBytes)
            .Select(adapter => new GpuInfo
            {
                Manufacturer = GpuVendors.GetName(adapter.VendorId),
                Model = adapter.Name,
                DedicatedMemoryBytes = adapter.DedicatedMemoryBytes,
                AvailableMemoryBytes = FindFreeMemory(adapter, nvidiaMemory)
            })
            .ToList();
    }

    private static long? FindFreeMemory(GraphicsAdapter adapter, IReadOnlyList<NvidiaMemory> nvidiaMemory)
    {
        if (adapter.VendorId != GpuVendors.NvidiaId)
        {
            return null;
        }

        // Identical cards share a device ID. Report no value instead of a value from the wrong card.
        var matches = nvidiaMemory.Where(memory => memory.DeviceId == adapter.DeviceId).ToList();
        return matches.Count == 1 ? matches[0].FreeBytes : null;
    }

    private IReadOnlyList<NvidiaMemory> ReadNvidiaMemory()
    {
        try
        {
            return nvidiaMemorySource.GetMemory();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "NVML is unavailable, free GPU memory is unknown");
            return [];
        }
    }
}
